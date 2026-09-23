using CleverSys.Application.Abstractions;
using CleverSys.Domain.Common;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Customers;

public sealed record ContactDto(string? Address, string? City, string? Phone, string? Mobile);

public sealed record CustomerDto(
    Guid Id,
    string Code,
    string CompanyName,
    string Name,
    CustomerType CustomerType,
    string? CardNumber,
    ContactDto Contact,
    decimal OpeningBalance,
    decimal CreditLimit,
    Guid? CurrencyId,
    Guid? AreaId,
    bool IsActive);

public sealed record CreateCustomerCommand(
    CustomerType CustomerType,
    string Code,
    string CompanyName,
    string Name,
    string? CardNumber,
    ContactDto? Contact,
    decimal OpeningBalance,
    decimal CreditLimit,
    Guid? CurrencyId,
    Guid? AreaId)
    : IRequest<Result<CustomerDto>>;

public sealed class CreateCustomerCommandValidator : AbstractValidator<CreateCustomerCommand>
{
    public CreateCustomerCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().WithMessage("كود العميل مطلوب.");
        RuleFor(x => x.CompanyName).NotEmpty().WithMessage("اسم الشركة مطلوب.");
        RuleFor(x => x.Name).NotEmpty().WithMessage("اسم العميل مطلوب.");
        RuleFor(x => x.OpeningBalance).GreaterThanOrEqualTo(0);
        RuleFor(x => x.CreditLimit).GreaterThanOrEqualTo(0);
    }
}

public sealed class CreateCustomerCommandHandler(
    IRepository<Customer> customers,
    IUnitOfWork unitOfWork)
    : IRequestHandler<CreateCustomerCommand, Result<CustomerDto>>
{
    public async Task<Result<CustomerDto>> Handle(CreateCustomerCommand request, CancellationToken ct)
    {
        var codeExists = await customers.Query()
            .AnyAsync(c => c.Code == request.Code.Trim() && !c.IsDeleted, ct);

        if (codeExists)
        {
            return Result<CustomerDto>.Failure("كود العميل مسجّل مسبقاً.");
        }

        var customer = Customer.Create(
            request.CustomerType,
            request.Code,
            request.CompanyName,
            request.Name,
            request.CardNumber,
            ToContactInfo(request.Contact),
            request.OpeningBalance,
            request.CreditLimit,
            request.CurrencyId,
            request.AreaId);

        customers.Add(customer);
        await unitOfWork.SaveChangesAsync(ct);

        return Result<CustomerDto>.Success(ToDto(customer));
    }

    internal static ContactInfo? ToContactInfo(ContactDto? contact) =>
        contact is null ? null : new ContactInfo(contact.Address, contact.City, contact.Phone, contact.Mobile);

    internal static ContactDto ToContactDto(ContactInfo contact) =>
        new(contact.Address, contact.City, contact.Phone, contact.Mobile);

    internal static CustomerDto ToDto(Customer customer) => new(
        customer.Id,
        customer.Code,
        customer.CompanyName,
        customer.Name,
        customer.CustomerType,
        customer.CardNumber,
        ToContactDto(customer.Contact),
        customer.OpeningBalance,
        customer.CreditLimit,
        customer.CurrencyId,
        customer.AreaId,
        customer.IsActive);
}