using CleverSys.Domain.Entities;

namespace CleverSys.Application.Features.Installments;

public sealed record InstallmentDto(
    Guid Id,
    int Sequence,
    DateTime DueDate,
    decimal Amount,
    decimal PaidAmount,
    bool IsPaid,
    DateTime? PaidAt);

public sealed record InstallmentPlanDto(
    Guid Id,
    Guid SalesInvoiceId,
    string InvoiceNumber,
    string? CustomerName,
    DateTime StartDate,
    int InstallmentCount,
    decimal DownPayment,
    decimal FinancedAmount,
    decimal TotalPaid,
    bool IsCompleted,
    List<InstallmentDto> Installments);

public sealed record InstallmentPlanListItemDto(
    Guid Id,
    Guid SalesInvoiceId,
    string InvoiceNumber,
    string? CustomerName,
    DateTime StartDate,
    int InstallmentCount,
    decimal DownPayment,
    decimal FinancedAmount,
    decimal TotalPaid,
    bool IsCompleted,
    int PaidCount,
    int OverdueCount,
    int PendingCount);

internal static class InstallmentMapper
{
    public static InstallmentPlanListItemDto ToListItem(InstallmentPlan plan, string? customerName, string? invoiceNumber, DateTime today)
    {
        var paid = plan.Installments.Count(i => i.IsPaid);
        var overdue = plan.Installments.Count(i => !i.IsPaid && i.DueDate < today);

        return new InstallmentPlanListItemDto(
            plan.Id,
            plan.SalesInvoiceId,
            invoiceNumber ?? string.Empty,
            customerName,
            plan.StartDate,
            plan.InstallmentCount,
            plan.DownPayment,
            plan.FinancedAmount,
            plan.Installments.Sum(i => i.PaidAmount),
            plan.IsCompleted,
            paid,
            overdue,
            plan.InstallmentCount - paid);
    }

    public static InstallmentPlanDto ToDto(InstallmentPlan plan, string? customerName, string? invoiceNumber) => new(
        plan.Id,
        plan.SalesInvoiceId,
        invoiceNumber ?? string.Empty,
        customerName,
        plan.StartDate,
        plan.InstallmentCount,
        plan.DownPayment,
        plan.FinancedAmount,
        plan.Installments.Sum(i => i.PaidAmount),
        plan.IsCompleted,
        plan.Installments
            .OrderBy(i => i.Sequence)
            .Select(i => new InstallmentDto(
                i.Id,
                i.Sequence,
                i.DueDate,
                i.Amount,
                i.PaidAmount,
                i.IsPaid,
                i.PaidAt))
            .ToList());
}