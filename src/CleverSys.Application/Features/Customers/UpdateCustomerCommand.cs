using CleverSys.Application.Abstractions;
using CleverSys.Domain.Common;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Customers;

public sealed record UpdateCustomerCommand(
    Guid Id,
    CustomerType CustomerType,
    string Code,
    string CompanyName,
    string Name,
    string? CardNumber,
    ContactDto? Contact,
    decimal CreditLimit,
    Guid? CurrencyId,
    Guid? AreaId)
    : IRequest<Result<CustomerDto>>;

public sealed class UpdateCustomerCommandValidator : AbstractValidator<UpdateCustomerCommand>
{
    public UpdateCustomerCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().WithMessage("كود العميل مطلوب.");
        RuleFor(x => x.CompanyName).NotEmpty().WithMessage("اسم الشركة مطلوب.");
        RuleFor(x => x.Name).NotEmpty().WithMessage("اسم العميل مطلوب.");
        RuleFor(x => x.CreditLimit).GreaterThanOrEqualTo(0).WithMessage("حد الائتمان لا يمكن أن يكون سالباً.");
    }
}

public sealed class UpdateCustomerCommandHandler(
    IRepository<Customer> customers,
    IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateCustomerCommand, Result<CustomerDto>>
{
    public async Task<Result<CustomerDto>> Handle(UpdateCustomerCommand request, CancellationToken ct)
    {
        var customer = await customers.Query()
            .FirstOrDefaultAsync(c => c.Id == request.Id && !c.IsDeleted, ct);

        if (customer is null)
        {
            return Result<CustomerDto>.Failure("العميل غير موجود.");
        }

        var codeInUse = await customers.Query()
            .AnyAsync(c => c.Code == request.Code.Trim() && c.Id != request.Id && !c.IsDeleted, ct);

        if (codeInUse)
        {
            return Result<CustomerDto>.Failure("كود العميل مسجّل مسبقاً.");
        }

        customer.Edit(
            request.CustomerType,
            request.Code.Trim(),
            request.CompanyName.Trim(),
            request.Name.Trim(),
            string.IsNullOrWhiteSpace(request.CardNumber) ? null : request.CardNumber.Trim(),
            CreateCustomerCommandHandler.ToContactInfo(request.Contact) ?? new ContactInfo(null, null, null, null),
            request.CreditLimit,
            request.CurrencyId,
            request.AreaId);

        await unitOfWork.SaveChangesAsync(ct);

        return Result<CustomerDto>.Success(CreateCustomerCommandHandler.ToDto(customer));
    }
}