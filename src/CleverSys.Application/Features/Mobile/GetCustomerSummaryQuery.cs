using CleverSys.Application.Abstractions;
using CleverSys.Application.Services.PartnerLedger;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Mobile;

public sealed record CustomerInvoiceRowDto(
    Guid InvoiceId,
    string Number,
    DateTime InvoiceDate,
    decimal Total,
    decimal PaidAmount,
    decimal RemainingAmount,
    string Status,
    string PaymentType);

public sealed record CustomerPaymentRowDto(
    Guid PaymentId,
    string Number,
    DateTime PaymentDate,
    decimal Amount,
    string Method,
    string Status);

/// <summary>شاشة تفاصيل العميل: بياناته + رصيده + آخر فواتيره وآخر سندات القبض.</summary>
public sealed record CustomerSummaryDto(
    Guid CustomerId,
    string Code,
    string CompanyName,
    string Name,
    string CustomerType,
    string? Mobile,
    string? Phone,
    string? Address,
    string? City,
    decimal Balance,
    decimal CreditLimit,
    bool OverCreditLimit,
    bool IsActive,
    List<CustomerInvoiceRowDto> RecentInvoices,
    List<CustomerPaymentRowDto> RecentPayments);

public sealed record GetCustomerSummaryQuery(Guid CustomerId) : IRequest<Result<CustomerSummaryDto>>;

public sealed class GetCustomerSummaryQueryHandler(
    IRepository<Customer> customers,
    IRepository<SalesInvoice> salesInvoices,
    IRepository<CustomerPayment> payments,
    IPartnerLedgerService partnerLedger)
    : IRequestHandler<GetCustomerSummaryQuery, Result<CustomerSummaryDto>>
{
    public async Task<Result<CustomerSummaryDto>> Handle(GetCustomerSummaryQuery request, CancellationToken ct)
    {
        var customer = await customers.Query()
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == request.CustomerId && !c.IsDeleted, ct);

        if (customer is null)
        {
            return Result<CustomerSummaryDto>.Failure("العميل غير موجود.");
        }

        var balance = 0m;
        var balanceResult = await partnerLedger.GetCustomerBalanceAsync(customer.Id, ct);
        if (balanceResult.IsSuccess)
        {
            balance = balanceResult.Value;
        }

        var invoiceList = await salesInvoices.Query()
            .AsNoTracking()
            .Where(i => i.CustomerId == customer.Id && !i.IsDeleted)
            .OrderByDescending(i => i.InvoiceDate)
            .Take(20)
            .ToListAsync(ct);

        var paymentList = await payments.Query()
            .AsNoTracking()
            .Where(p => p.CustomerId == customer.Id && !p.IsDeleted)
            .OrderByDescending(p => p.PaymentDate)
            .Take(10)
            .ToListAsync(ct);

        var dto = new CustomerSummaryDto(
            customer.Id,
            customer.Code,
            customer.CompanyName,
            customer.Name,
            customer.CustomerType.ToString(),
            customer.Contact.Mobile,
            customer.Contact.Phone,
            customer.Contact.Address,
            customer.Contact.City,
            balance,
            customer.CreditLimit,
            customer.CreditLimit > 0m && balance > customer.CreditLimit,
            customer.IsActive,
            invoiceList.Select(i => new CustomerInvoiceRowDto(
                i.Id,
                i.Number,
                i.InvoiceDate,
                i.Total,
                i.PaidAmount,
                i.RemainingAmount,
                i.Status.ToString(),
                i.PaymentType.ToString())).ToList(),
            paymentList.Select(p => new CustomerPaymentRowDto(
                p.Id,
                p.Number,
                p.PaymentDate,
                p.Amount,
                p.PaymentMethod.ToString(),
                p.Status.ToString())).ToList());

        return Result<CustomerSummaryDto>.Success(dto);
    }
}
