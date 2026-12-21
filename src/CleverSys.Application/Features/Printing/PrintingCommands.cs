using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using CompanyProfileEntity = CleverSys.Domain.Entities.CompanyProfile;

namespace CleverSys.Application.Features.Printing;

[LicenseExempt]
public sealed record EnqueuePrintJobCommand(
    ReceiptDocumentType DocumentType,
    Guid DocumentId,
    string? PrinterName = null,
    bool IsReprint = false,
    Guid? ReprintOfJobId = null,
    int? Copies = null)
    : IRequest<Result<PrintJobDto>>;

public sealed class EnqueuePrintJobCommandValidator : AbstractValidator<EnqueuePrintJobCommand>
{
    public EnqueuePrintJobCommandValidator()
    {
        RuleFor(x => x.DocumentType).NotEqual(ReceiptDocumentType.None).WithMessage("نوع المستند غير معروف.");
        RuleFor(x => x.DocumentId).NotEqual(Guid.Empty).WithMessage("مرجع المستند مطلوب.");
        RuleFor(x => x.Copies)
            .Must(c => c is null || (c is >= 1 and <= Domain.Entities.ReceiptTemplate.MaxCopies))
            .WithMessage($"عدد النسخ بين 1 و {Domain.Entities.ReceiptTemplate.MaxCopies}.");
    }
}

[LicenseExempt]
public sealed record ReprintPrintJobCommand(
    ReceiptDocumentType DocumentType,
    Guid DocumentId,
    Guid OriginalJobId,
    string? PrinterName = null)
    : IRequest<Result<PrintJobDto>>;

[LicenseExempt]
public sealed record RetryPrintJobCommand(Guid JobId) : IRequest<Result<PrintJobDto>>;

public sealed record StartPrintJobCommand(Guid JobId) : IRequest<Result<PrintJobDto>>;

public sealed record CompletePrintJobCommand(Guid JobId) : IRequest<Result<PrintJobDto>>;

public sealed record FailPrintJobCommand(Guid JobId, string Error) : IRequest<Result<PrintJobDto>>;

public sealed class FailPrintJobCommandValidator : AbstractValidator<FailPrintJobCommand>
{
    public FailPrintJobCommandValidator()
    {
        RuleFor(x => x.Error).NotEmpty().WithMessage("وصف الخطأ مطلوب.");
    }
}

public sealed class EnqueuePrintJobCommandHandler(
    IRepository<CompanyProfileEntity> profiles,
    IRepository<ReceiptTemplate> templates,
    IRepository<SalesInvoice> invoices,
    IRepository<SalesReturn> salesReturns,
    IRepository<CustomerPayment> customerPayments,
    IRepository<SalesCreditNote> creditNotes,
    IRepository<SalesDebitNote> debitNotes,
    IRepository<Warehouse> warehouses,
    IRepository<PrintJob> jobs,
    IUnitOfWork unitOfWork)
    : IRequestHandler<EnqueuePrintJobCommand, Result<PrintJobDto>>
{
    public async Task<Result<PrintJobDto>> Handle(EnqueuePrintJobCommand request, CancellationToken ct)
    {
        var profile = await profiles.Query().FirstOrDefaultAsync(p => !p.IsDeleted, ct);
        if (profile is null)
        {
            return Result<PrintJobDto>.Failure("حدد بيانات الشركة أولاً من شاشة الإعدادات.");
        }

        var template = await PrintingResolver.ResolveTemplateAsync(templates, request.DocumentType, profile, ct);
        if (template is null)
        {
            return Result<PrintJobDto>.Failure("لا يوجد قالب طباعة مفعّل يغطي هذا المستند.");
        }

        var document = await PrintingResolver.ResolveDocumentAsync(
            invoices, salesReturns, customerPayments, creditNotes, debitNotes,
            request.DocumentType, request.DocumentId, request.IsReprint, ct);
        if (document is null)
        {
            return Result<PrintJobDto>.Failure("المستند غير موجود.");
        }

        var branchLayout = await PrintingResolver.ResolveBranchAsync(warehouses, document.Value.WarehouseId, ct);

        var job = PrintJob.Create(
            request.DocumentType,
            request.DocumentId,
            document.Value.Number,
            template.Id,
            template.Version,
            profile.Id,
            profile.LayoutVersion,
            branchLayout.BranchId,
            branchLayout.LayoutVersion,
            request.Copies ?? template.Copies,
            request.PrinterName,
            request.IsReprint,
            request.ReprintOfJobId);

        jobs.Add(job);
        await unitOfWork.SaveChangesAsync(ct);

        return Result<PrintJobDto>.Success(PrintJobMapper.ToDto(job));
    }
}

public sealed class ReprintPrintJobCommandHandler(
    IRepository<PrintJob> jobs,
    IUnitOfWork unitOfWork)
    : IRequestHandler<ReprintPrintJobCommand, Result<PrintJobDto>>
{
    public async Task<Result<PrintJobDto>> Handle(ReprintPrintJobCommand request, CancellationToken ct)
    {
        var original = await jobs.Query()
            .FirstOrDefaultAsync(j => j.Id == request.OriginalJobId
                && j.DocumentType == request.DocumentType
                && j.DocumentId == request.DocumentId
                && !j.IsDeleted, ct);

        if (original is null)
        {
            return Result<PrintJobDto>.Failure("الطباعة الأصلية غير موجودة.");
        }

        var job = PrintJob.Create(
            request.DocumentType,
            request.DocumentId,
            original.DocumentNumber,
            original.TemplateId,
            original.TemplateVersion,
            original.ProfileId,
            original.ProfileLayoutVersion,
            original.BranchId,
            original.BranchLayoutVersion,
            original.Copies,
            request.PrinterName ?? original.PrinterName,
            isReprint: true,
            reprintOfJobId: original.Id);

        jobs.Add(job);
        await unitOfWork.SaveChangesAsync(ct);

        return Result<PrintJobDto>.Success(PrintJobMapper.ToDto(job));
    }
}

public sealed class RetryPrintJobCommandHandler(
    IRepository<PrintJob> jobs,
    IUnitOfWork unitOfWork)
    : IRequestHandler<RetryPrintJobCommand, Result<PrintJobDto>>
{
    public async Task<Result<PrintJobDto>> Handle(RetryPrintJobCommand request, CancellationToken ct)
    {
        var job = await jobs.Query().FirstOrDefaultAsync(j => j.Id == request.JobId && !j.IsDeleted, ct);
        if (job is null)
        {
            return Result<PrintJobDto>.Failure("مهمة الطباعة غير موجودة.");
        }

        try
        {
            job.Retry();
        }
        catch (InvalidOperationException ex)
        {
            return Result<PrintJobDto>.Failure(ex.Message);
        }

        await unitOfWork.SaveChangesAsync(ct);

        return Result<PrintJobDto>.Success(PrintJobMapper.ToDto(job));
    }
}

public sealed class StartPrintJobCommandHandler(
    IRepository<PrintJob> jobs,
    IUnitOfWork unitOfWork)
    : IRequestHandler<StartPrintJobCommand, Result<PrintJobDto>>
{
    public async Task<Result<PrintJobDto>> Handle(StartPrintJobCommand request, CancellationToken ct)
    {
        var job = await jobs.Query().FirstOrDefaultAsync(j => j.Id == request.JobId && !j.IsDeleted, ct);
        if (job is null)
        {
            return Result<PrintJobDto>.Failure("مهمة الطباعة غير موجودة.");
        }

        try
        {
            job.MarkProcessing();
        }
        catch (InvalidOperationException ex)
        {
            return Result<PrintJobDto>.Failure(ex.Message);
        }

        await unitOfWork.SaveChangesAsync(ct);

        return Result<PrintJobDto>.Success(PrintJobMapper.ToDto(job));
    }
}

public sealed class CompletePrintJobCommandHandler(
    IRepository<PrintJob> jobs,
    IUnitOfWork unitOfWork)
    : IRequestHandler<CompletePrintJobCommand, Result<PrintJobDto>>
{
    public async Task<Result<PrintJobDto>> Handle(CompletePrintJobCommand request, CancellationToken ct)
    {
        var job = await jobs.Query().FirstOrDefaultAsync(j => j.Id == request.JobId && !j.IsDeleted, ct);
        if (job is null)
        {
            return Result<PrintJobDto>.Failure("مهمة الطباعة غير موجودة.");
        }

        try
        {
            if (job.Status == PrintJobStatus.Queued)
            {
                job.MarkProcessing();
            }

            job.MarkPrinted();
        }
        catch (InvalidOperationException ex)
        {
            return Result<PrintJobDto>.Failure(ex.Message);
        }

        await unitOfWork.SaveChangesAsync(ct);

        return Result<PrintJobDto>.Success(PrintJobMapper.ToDto(job));
    }
}

public sealed class FailPrintJobCommandHandler(
    IRepository<PrintJob> jobs,
    IUnitOfWork unitOfWork)
    : IRequestHandler<FailPrintJobCommand, Result<PrintJobDto>>
{
    public async Task<Result<PrintJobDto>> Handle(FailPrintJobCommand request, CancellationToken ct)
    {
        var job = await jobs.Query().FirstOrDefaultAsync(j => j.Id == request.JobId && !j.IsDeleted, ct);
        if (job is null)
        {
            return Result<PrintJobDto>.Failure("مهمة الطباعة غير موجودة.");
        }

        try
        {
            job.MarkFailed(request.Error);
        }
        catch (InvalidOperationException ex)
        {
            return Result<PrintJobDto>.Failure(ex.Message);
        }

        await unitOfWork.SaveChangesAsync(ct);

        return Result<PrintJobDto>.Success(PrintJobMapper.ToDto(job));
    }
}