using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.CompanyProfile;
using CleverSys.Application.Features.ReceiptTemplates;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;
using CompanyProfileEntity = CleverSys.Domain.Entities.CompanyProfile;

namespace CleverSys.Application.Features.Printing;

/// <summary>
/// يسترجع كل ما يلزم لرسم معاينة الإيصال دون إنشاء مهمة طباعة في قاعدة البيانات.
/// يسلك نفس مسار أمر الإدراج (نفس القالب/المستند/الفرع) لتطابق المعاينة المطبوع تماماً.
/// </summary>
public sealed record GetReceiptPreviewQuery(
    ReceiptDocumentType DocumentType,
    Guid DocumentId,
    bool IsReprint = false)
    : IRequest<Result<ReceiptPreviewDto>>;

public sealed record ReceiptPreviewDto(
    PrintJobDto Job,
    ReceiptTemplateDto Template,
    CompanyProfileDto Profile,
    BranchDto? Branch);

public sealed class GetReceiptPreviewQueryHandler(
    IRepository<CompanyProfileEntity> profiles,
    IRepository<ReceiptTemplate> templates,
    IRepository<SalesInvoice> invoices,
    IRepository<SalesReturn> salesReturns,
    IRepository<CustomerPayment> customerPayments,
    IRepository<SalesCreditNote> creditNotes,
    IRepository<SalesDebitNote> debitNotes,
    IRepository<Warehouse> warehouses,
    IRepository<Branch> branches)
    : IRequestHandler<GetReceiptPreviewQuery, Result<ReceiptPreviewDto>>
{
    public async Task<Result<ReceiptPreviewDto>> Handle(GetReceiptPreviewQuery request, CancellationToken ct)
    {
        if (request.DocumentType == ReceiptDocumentType.None || request.DocumentId == Guid.Empty)
        {
            return Result<ReceiptPreviewDto>.Failure("نوع المستند أو مرجعه غير معروف.");
        }

        var profile = await profiles.Query()
            .Include(p => p.Names)
            .Include(p => p.LegalFooters)
            .Include(p => p.ReturnPolicies)
            .FirstOrDefaultAsync(p => !p.IsDeleted, ct);
        if (profile is null)
        {
            return Result<ReceiptPreviewDto>.Failure("حدد بيانات الشركة أولاً من شاشة الإعدادات.");
        }

        var template = await PrintingResolver.ResolveTemplateAsync(templates, request.DocumentType, profile, ct);
        if (template is null)
        {
            return Result<ReceiptPreviewDto>.Failure("لا يوجد قالب طباعة مفعّل يغطي هذا المستند.");
        }

        var document = await PrintingResolver.ResolveDocumentAsync(
            invoices, salesReturns, customerPayments, creditNotes, debitNotes,
            request.DocumentType, request.DocumentId, request.IsReprint, ct);
        if (document is null)
        {
            return Result<ReceiptPreviewDto>.Failure("المستند غير موجود.");
        }

        var branchLayout = await PrintingResolver.ResolveBranchAsync(warehouses, document.Value.WarehouseId, ct);

        BranchDto? branch = null;
        if (branchLayout.BranchId is { } branchId)
        {
            var entity = await branches.Query()
                .Include(b => b.HeaderOverrides)
                .Include(b => b.FooterOverrides)
                .FirstOrDefaultAsync(b => b.Id == branchId && !b.IsDeleted, ct);
            branch = entity is null ? null : CompanyProfileMapper.ToDto(entity);
        }

        var job = new PrintJobDto(
            Id: Guid.Empty,
            DocumentType: request.DocumentType,
            DocumentId: request.DocumentId,
            DocumentNumber: document.Value.Number,
            TemplateId: template.Id,
            TemplateVersion: template.Version,
            ProfileId: profile.Id,
            ProfileLayoutVersion: profile.LayoutVersion,
            BranchId: branchLayout.BranchId,
            BranchLayoutVersion: branchLayout.LayoutVersion,
            Copies: template.Copies,
            PrinterName: null,
            IsReprint: request.IsReprint,
            ReprintOfJobId: null,
            Status: PrintJobStatus.Queued,
            Attempts: 0,
            LastError: null,
            PrintedAt: null,
            CreatedAt: DateTime.UtcNow);

        return Result<ReceiptPreviewDto>.Success(new ReceiptPreviewDto(
            job,
            ReceiptTemplateMapper.ToDto(template),
            CompanyProfileMapper.ToDto(profile),
            branch));
    }
}