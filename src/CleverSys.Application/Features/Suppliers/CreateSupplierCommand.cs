using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Customers;
using CleverSys.Domain.Common;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Suppliers;

public sealed record SupplierDto(
    Guid Id,
    string Code,
    string CompanyName,
    string Name,
    SupplierType SupplierType,
    string? CardNumber,
    ContactDto Contact,
    decimal OpeningBalance,
    decimal CreditLimit,
    Guid? CurrencyId,
    Guid? AreaId,
    bool IsActive);

public sealed record CreateSupplierCommand(
    SupplierType SupplierType,
    string Code,
    string CompanyName,
    string Name,
    string? CardNumber,
    ContactDto? Contact,
    decimal OpeningBalance,
    decimal CreditLimit,
    Guid? CurrencyId,
    Guid? AreaId)
    : IRequest<Result<SupplierDto>>;

public sealed class CreateSupplierCommandValidator : AbstractValidator<CreateSupplierCommand>
{
    public CreateSupplierCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().WithMessage("كود المورد مطلوب.");
        RuleFor(x => x.CompanyName).NotEmpty().WithMessage("اسم الشركة مطلوب.");
        RuleFor(x => x.Name).NotEmpty().WithMessage("اسم المورد مطلوب.");
        RuleFor(x => x.OpeningBalance).GreaterThanOrEqualTo(0);
        RuleFor(x => x.CreditLimit).GreaterThanOrEqualTo(0);
    }
}

public sealed class CreateSupplierCommandHandler(
    IRepository<Supplier> suppliers,
    IUnitOfWork unitOfWork)
    : IRequestHandler<CreateSupplierCommand, Result<SupplierDto>>
{
    public async Task<Result<SupplierDto>> Handle(CreateSupplierCommand request, CancellationToken ct)
    {
        var codeExists = await suppliers.Query()
            .AnyAsync(s => s.Code == request.Code.Trim() && !s.IsDeleted, ct);

        if (codeExists)
        {
            return Result<SupplierDto>.Failure("كود المورد مسجّل مسبقاً.");
        }

        var supplier = Supplier.Create(
            request.SupplierType,
            request.Code,
            request.CompanyName,
            request.Name,
            request.CardNumber,
            ToContactInfo(request.Contact),
            request.OpeningBalance,
            request.CreditLimit,
            request.CurrencyId,
            request.AreaId);

        suppliers.Add(supplier);
        await unitOfWork.SaveChangesAsync(ct);

        return Result<SupplierDto>.Success(ToDto(supplier));
    }

    internal static ContactInfo? ToContactInfo(ContactDto? contact) =>
        contact is null ? null : new ContactInfo(contact.Address, contact.City, contact.Phone, contact.Mobile);

    internal static ContactDto ToContactDto(ContactInfo contact) =>
        new(contact.Address, contact.City, contact.Phone, contact.Mobile);

    internal static SupplierDto ToDto(Supplier supplier) => new(
        supplier.Id,
        supplier.Code,
        supplier.CompanyName,
        supplier.Name,
        supplier.SupplierType,
        supplier.CardNumber,
        ToContactDto(supplier.Contact),
        supplier.OpeningBalance,
        supplier.CreditLimit,
        supplier.CurrencyId,
        supplier.AreaId,
        supplier.IsActive);
}