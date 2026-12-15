using CleverSys.Application.Abstractions;
using CleverSys.Application.Services.PartnerLedger;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Reports;

public sealed record TopSellerDto(string ItemName, decimal Quantity, decimal Revenue);

public sealed record DashboardDto(
    int SalesCountToday,
    decimal SalesTotalToday,
    int SalesCountMonth,
    decimal SalesTotalMonth,
    decimal ReturnsTotalMonth,
    decimal ExpensesToday,
    decimal ExpensesMonth,
    decimal PurchasesMonth,
    decimal OutstandingReceivables,
    decimal OutstandingPayables,
    int LowStockItemCount,
    List<TopSellerDto> TopSellers);

public sealed record GetDashboardQuery(DateOnly? From = null, DateOnly? To = null)
    : IRequest<Result<DashboardDto>>;

public sealed class GetDashboardQueryHandler(
    IRepository<SalesInvoice> salesInvoices,
    IRepository<SalesInvoiceItem> salesItems,
    IRepository<Supplier> suppliers,
    IRepository<Expense> expenses,
    IRepository<PurchaseInvoice> purchaseInvoices,
    IRepository<Item> items,
    IPartnerLedgerService partnerLedger)
    : IRequestHandler<GetDashboardQuery, Result<DashboardDto>>
{
    public async Task<Result<DashboardDto>> Handle(GetDashboardQuery request, CancellationToken ct)
    {
        var today = DateTime.Today;
        var monthStart = new DateTime(today.Year, today.Month, 1);

        var posted = salesInvoices.Query().AsNoTracking().Where(i => i.Status == InvoiceStatus.Posted && !i.IsDeleted);

        var todayCount = await posted.Where(i => i.InvoiceDate >= today).CountAsync(ct);
        var todayTotal = await posted.Where(i => i.InvoiceDate >= today).SumAsync(i => (decimal?)i.Total - i.ReturnedAmount, ct) ?? 0;

        var monthCount = await posted.Where(i => i.InvoiceDate >= monthStart).CountAsync(ct);
        var monthTotal = await posted.Where(i => i.InvoiceDate >= monthStart).SumAsync(i => (decimal?)i.Total - i.ReturnedAmount, ct) ?? 0;

        var expensesToday = await expenses.Query().AsNoTracking()
            .Where(e => !e.IsDeleted && e.ExpenseDate >= today)
            .SumAsync(e => (decimal?)e.Amount, ct) ?? 0;

        var expensesMonth = await expenses.Query().AsNoTracking()
            .Where(e => !e.IsDeleted && e.ExpenseDate >= monthStart)
            .SumAsync(e => (decimal?)e.Amount, ct) ?? 0;

        var purchasesMonth = await purchaseInvoices.Query().AsNoTracking()
            .Where(p => p.Status == InvoiceStatus.Posted && !p.IsDeleted && p.InvoiceDate >= monthStart)
            .SumAsync(p => (decimal?)p.Total, ct) ?? 0;

        var customerIds = await salesInvoices.Query().AsNoTracking()
            .Where(i => i.CustomerId.HasValue && !i.IsDeleted)
            .Select(i => i.CustomerId!.Value)
            .Distinct()
            .ToListAsync(ct);

        var customerBalances = await partnerLedger.GetCustomerBalancesAsync(customerIds, ct);
        var outstandingReceivables = customerBalances.IsSuccess
            ? customerBalances.Value!.Select(x => x.Value).Where(v => v > 0).Sum()
            : 0m;

        var supplierIds = await suppliers.Query().AsNoTracking()
            .Where(s => !s.IsDeleted)
            .Select(s => s.Id)
            .ToListAsync(ct);

        var supplierBalances = await partnerLedger.GetSupplierBalancesAsync(supplierIds, ct);
        var outstandingPayables = supplierBalances.IsSuccess
            ? supplierBalances.Value!.Select(x => x.Value).Where(v => v > 0).Sum()
            : 0m;

        var lowStockItemCount = await items.Query().AsNoTracking()
            .Where(i => !i.IsDeleted && i.IsActive && i.Stocks.Any(s => s.Quantity <= s.DangerQuantity))
            .CountAsync(ct);

        // بنقرأ سطور البيع من مجموعتها مباشرة بأعمدة بسيطة، والتجميع بيحصل في الذاكرة
        // عشان الاستعلام يفضل قابل للترجمة على كل إصدارات EF.
        var topSellerRows = await salesItems.Query().AsNoTracking()
            .Where(it => it.Invoice.Status == InvoiceStatus.Posted
                && !it.Invoice.IsDeleted
                && it.Invoice.InvoiceDate >= monthStart)
            .Select(it => new
            {
                it.Item.Name,
                it.Quantity,
                Revenue = (it.FinalPrice * it.Quantity) - it.DiscountAmount
            })
            .ToListAsync(ct);

        var topSellers = topSellerRows
            .GroupBy(g => g.Name)
            .OrderByDescending(g => g.Sum(x => x.Revenue))
            .Select(g => new TopSellerDto(g.Key, g.Sum(x => x.Quantity), g.Sum(x => x.Revenue)))
            .Take(10)
            .ToList();

        var returnedTotalMonth = await posted.Where(i => i.InvoiceDate >= monthStart).SumAsync(i => (decimal?)i.ReturnedAmount, ct) ?? 0;

        var dto = new DashboardDto(
            todayCount,
            todayTotal,
            monthCount,
            monthTotal,
            returnedTotalMonth,
            expensesToday,
            expensesMonth,
            purchasesMonth,
            outstandingReceivables,
            outstandingPayables,
            lowStockItemCount,
            topSellers);

        return Result<DashboardDto>.Success(dto);
    }
}

