using CleverSys.Application.Abstractions;
using CleverSys.Application.Accounting;
using CleverSys.Application.Features.Treasury;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Shifts;

public sealed record ShiftDto(
    Guid Id,
    Guid UserId,
    string CashierName,
    DateTime OpenedAt,
    decimal OpeningBalance,
    DateTime? ClosedAt,
    decimal ExpectedCash,
    decimal? CountedCash,
    decimal? Difference,
    ShiftStatus Status,
    string? Notes,
    string? DifferenceReason = null,
    string? ForceClosedBy = null);

public sealed record OpenShiftCommand(Guid UserId, decimal OpeningBalance, DateTime? OpenedAt = null)
    : IRequest<Result<ShiftDto>>;

public sealed class OpenShiftCommandValidator : AbstractValidator<OpenShiftCommand>
{
    public OpenShiftCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.OpeningBalance).GreaterThanOrEqualTo(0).WithMessage("رصيد البداية لا يمكن أن يكون سالباً.");
    }
}

/// <summary>
/// إقفال وردية. <paramref name="DifferenceReason"/> إلزامي لو النقدية المعدودة مش مطابقة للمتوقع،
/// والإقفال لوردية موظف تاني مسموح لصاحب المحل/المدير بس وبيتسجل باسمه (إقفال إجباري).
/// </summary>
public sealed record CloseShiftCommand(
    Guid ShiftId,
    decimal CountedCash,
    string? Notes = null,
    string? DifferenceReason = null)
    : IRequest<Result<ShiftDto>>;

public sealed class CloseShiftCommandValidator : AbstractValidator<CloseShiftCommand>
{
    public CloseShiftCommandValidator()
    {
        RuleFor(x => x.ShiftId).NotEmpty();
        RuleFor(x => x.CountedCash).GreaterThanOrEqualTo(0).WithMessage("النقود المعدودة لا يمكن أن تكون سالبة.");
    }
}

public sealed record GetOpenShiftQuery(Guid UserId) : IRequest<Result<ShiftDto?>>;

public sealed record ListShiftsQuery(int Page = 1, int PageSize = 50)
    : IRequest<Result<PagedResult<ShiftDto>>>;

/// <summary>الورديات المفتوحة كلها — لصاحب المحل والمدير عشان يختاروا يبيعوا على وردية مين.</summary>
public sealed record ListOpenShiftsQuery : IRequest<Result<IReadOnlyList<ShiftDto>>>;

/// <summary>تقرير إقفال الوردية — المتوقع من حركة الوردية نفسها (مش رصيد الخزنة الكلي) مع حركات الخزنة خلال الوردية قبل تأكيد الإقفال.</summary>
public sealed record ShiftCloseSummaryDto(
    Guid ShiftId,
    string CashierName,
    DateTime OpenedAt,
    decimal OpeningBalance,
    decimal ExpectedCash,
    decimal InTotal,
    decimal OutTotal,
    IReadOnlyList<TreasuryMovementRowDto> Rows);

public sealed record GetShiftCloseSummaryQuery(Guid ShiftId)
    : IRequest<Result<ShiftCloseSummaryDto>>;

/// <summary>
/// مستند تسليم الوردية: الأرقام اللي الموظف بيسلّم على أساسها الدرج —
/// فواتير ومرتجعات ومصاريف وتحصيلات، والرصيد المتوقع، والمعدود والفرق وسببه.
/// بيشتغل للوردية المفتوحة (تسليم جاري) وللمقفولة (نسخة التسليم النهائية).
/// </summary>
public sealed record ShiftHandoverDto(
    Guid ShiftId,
    Guid UserId,
    string CashierName,
    DateTime OpenedAt,
    DateTime? ClosedAt,
    ShiftStatus Status,
    decimal OpeningBalance,
    int SalesCount,
    decimal SalesTotal,
    decimal ReturnsTotal,
    decimal ExpensesTotal,
    decimal CustomerPaymentsTotal,
    decimal ExpectedCash,
    decimal? CountedCash,
    decimal? Difference,
    string? DifferenceReason,
    string? ForceClosedBy,
    string? Notes,
    IReadOnlyList<TreasuryMovementRowDto> Rows);

public sealed record GetShiftHandoverQuery(Guid ShiftId) : IRequest<Result<ShiftHandoverDto>>;

/// <summary>
/// وردية منسية: وردية لسه مفتوحة بعد عدد ساعات الحد — بتفضل مفتوحة (مبتتقفلش لوحدها)
/// والبينات دي بتوصل تنبيه لصاحب المحل/المدير.
/// </summary>
public sealed record StaleShiftDto(
    Guid ShiftId,
    Guid UserId,
    string CashierName,
    DateTime OpenedAt,
    double HoursOpen);

/// <summary>الورديات المفتوحة اللي عدّت حد الساعات — تنبيه الوردية المنسية.</summary>
public sealed record ListStaleShiftsQuery(double MinHours = 14) : IRequest<Result<IReadOnlyList<StaleShiftDto>>>;

internal static class ShiftMapper
{
    /// <param name="expectedCashOverride">
    /// للوردية المفتوحة: المتوقع الحالي محسوب من <see cref="ShiftCashCalculator"/>،
    /// لأن العمود المحفوظ بيتكتب وقت الإقفال بس وبيقعد صفر طول ما الوردية مفتوحة.
    /// </param>
    public static ShiftDto ToDto(CashierShift shift, string cashierName, decimal? expectedCashOverride = null) => new(
        shift.Id,
        shift.UserId,
        cashierName,
        shift.OpenedAt,
        shift.OpeningBalance,
        shift.ClosedAt,
        expectedCashOverride ?? shift.ExpectedCash,
        shift.CountedCash,
        shift.Difference,
        shift.Status,
        shift.Notes,
        shift.DifferenceReason,
        shift.ForceClosedBy);
}

public sealed class ShiftHandlers(
    IRepository<CashierShift> shifts,
    IRepository<SalesInvoice> salesInvoices,
    IRepository<SalesReturn> salesReturns,
    IRepository<Expense> expenses,
    IRepository<CustomerPayment> customerPayments,
    IRepository<PurchaseInvoice> purchaseInvoices,
    IRepository<PurchaseReturn> purchaseReturns,
    IRepository<SupplierPayment> supplierPayments,
    IRepository<SalesCreditNote> creditNotes,
    IRepository<SalesDebitNote> debitNotes,
    IRepository<JournalEntry> journalEntries,
    IRepository<User> users,
    IAccountDefaultsService accountDefaults,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser)
    : IRequestHandler<OpenShiftCommand, Result<ShiftDto>>,
      IRequestHandler<CloseShiftCommand, Result<ShiftDto>>,
      IRequestHandler<GetOpenShiftQuery, Result<ShiftDto?>>,
      IRequestHandler<ListShiftsQuery, Result<PagedResult<ShiftDto>>>,
      IRequestHandler<ListOpenShiftsQuery, Result<IReadOnlyList<ShiftDto>>>,
      IRequestHandler<ListStaleShiftsQuery, Result<IReadOnlyList<StaleShiftDto>>>,
      IRequestHandler<GetShiftCloseSummaryQuery, Result<ShiftCloseSummaryDto>>,
      IRequestHandler<GetShiftHandoverQuery, Result<ShiftHandoverDto>>
{
    /// <summary>المصدر الوحيد لأرقام نقدية الوردية — كل handler هنا بياخد الرقم منه.</summary>
    private ShiftCashCalculator Cash => new(salesInvoices, salesReturns, customerPayments, expenses, purchaseInvoices, purchaseReturns, supplierPayments, creditNotes, debitNotes);

    public async Task<Result<ShiftDto>> Handle(OpenShiftCommand request, CancellationToken ct)
    {
        var hasOpenShift = await shifts.Query()
            .AnyAsync(s => s.UserId == request.UserId && s.Status == ShiftStatus.Open, ct);

        if (hasOpenShift)
        {
            return Result<ShiftDto>.Failure("يوجد وردية مفتوحة بالفعل لهذا المستخدم — أغلقها أولاً.");
        }

        var shift = CashierShift.Open(request.UserId, request.OpeningBalance, request.OpenedAt);
        shifts.Add(shift);
        await unitOfWork.SaveChangesAsync(ct);

        var cashier = await users.Query().FirstAsync(u => u.Id == request.UserId, ct);
        return Result<ShiftDto>.Success(ShiftMapper.ToDto(shift, cashier.DisplayName));
    }

    public async Task<Result<ShiftDto>> Handle(CloseShiftCommand request, CancellationToken ct)
    {
        var shift = await shifts.Query()
            .Include(s => s.Cashier)
            .FirstOrDefaultAsync(s => s.Id == request.ShiftId && s.Status == ShiftStatus.Open, ct);

        if (shift is null)
        {
            return Result<ShiftDto>.Failure("الوردية غير موجودة أو مغلقة بالفعل.");
        }

        // الإقفال لوردية موظف تاني: صاحب المحل/المدير بس، وبيتسجل مين اللي قفلها.
        var isOwner = shift.UserId == currentUser.UserId;
        var canForceClose = currentUser.Role is UserRole.Admin or UserRole.Manager;
        if (!isOwner && !canForceClose)
        {
            return Result<ShiftDto>.Failure("مش من حقك تقفل وردية موظف تاني — الإقفال ده لصاحب المحل أو المدير.");
        }

        var expectedCash = (await Cash.CalculateAsync(shift, ct)).ExpectedCash;
        var difference = request.CountedCash - expectedCash;
        if (difference != 0 && string.IsNullOrWhiteSpace(request.DifferenceReason))
        {
            return Result<ShiftDto>.Failure(
                $"الفرق {(difference > 0 ? "زيادة" : "عجز")} {Math.Abs(difference):N2} — لازم تكتب سببه قبل الإقفال.");
        }

        shift.Close(
            expectedCash,
            request.CountedCash,
            request.Notes,
            request.DifferenceReason,
            isOwner ? null : currentUser.Username);

        await unitOfWork.SaveChangesAsync(ct);

        return Result<ShiftDto>.Success(ShiftMapper.ToDto(shift, shift.Cashier?.DisplayName ?? string.Empty));
    }

    public async Task<Result<ShiftDto?>> Handle(GetOpenShiftQuery request, CancellationToken ct)
    {
        var shift = await shifts.Query()
            .AsNoTracking()
            .Include(s => s.Cashier)
            .FirstOrDefaultAsync(s => s.UserId == request.UserId && s.Status == ShiftStatus.Open, ct);

        if (shift is null)
        {
            return Result<ShiftDto?>.Success(null);
        }

        var cash = await Cash.CalculateAsync(shift, ct);
        return Result<ShiftDto?>.Success(ShiftMapper.ToDto(shift, shift.Cashier?.DisplayName ?? string.Empty, cash.ExpectedCash));
    }

    public async Task<Result<PagedResult<ShiftDto>>> Handle(ListShiftsQuery request, CancellationToken ct)
    {
        var query = shifts.Query()
            .Include(s => s.Cashier)
            .OrderByDescending(s => s.OpenedAt);

        var total = await query.CountAsync(ct);
        var items = await query
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(ct);

        var dtos = new List<ShiftDto>(items.Count);
        foreach (var s in items)
        {
            // الوردية المفتوحة مالهاش رقم محفوظ بعد، فبيتحسب من نفس المصدر لحظيًا.
            var liveExpected = s.Status == ShiftStatus.Open
                ? (await Cash.CalculateAsync(s, ct)).ExpectedCash
                : (decimal?)null;

            dtos.Add(ShiftMapper.ToDto(s, s.Cashier?.DisplayName ?? string.Empty, liveExpected));
        }

        return Result<PagedResult<ShiftDto>>.Success(new PagedResult<ShiftDto>(dtos, request.Page, request.PageSize, total));
    }

    public async Task<Result<IReadOnlyList<ShiftDto>>> Handle(ListOpenShiftsQuery request, CancellationToken ct)
    {
        var items = await shifts.Query()
            .AsNoTracking()
            .Include(s => s.Cashier)
            .Where(s => !s.IsDeleted && s.Status == ShiftStatus.Open)
            .OrderBy(s => s.OpenedAt)
            .ToListAsync(ct);

        var dtos = items.Select(s => ShiftMapper.ToDto(s, s.Cashier?.DisplayName ?? string.Empty)).ToList();
        return Result<IReadOnlyList<ShiftDto>>.Success(dtos);
    }

    /// <summary>
    /// الوردية المنسية: بتفضل مفتوحة زي ما هي — مفيش إقفال تلقائي — والبينات بترجع
    /// لصاحب المحل/المدير عشان ياخد باله ويقفلها بإيده.
    /// </summary>
    public async Task<Result<IReadOnlyList<StaleShiftDto>>> Handle(ListStaleShiftsQuery request, CancellationToken ct)
    {
        var minHours = request.MinHours <= 0 ? 14d : request.MinHours;
        var now = DateTime.Now;
        var cutoff = now.AddHours(-minHours);

        var items = await shifts.Query()
            .AsNoTracking()
            .Include(s => s.Cashier)
            .Where(s => !s.IsDeleted && s.Status == ShiftStatus.Open && s.OpenedAt <= cutoff)
            .OrderBy(s => s.OpenedAt)
            .ToListAsync(ct);

        var dtos = items
            .Select(s => new StaleShiftDto(
                s.Id,
                s.UserId,
                s.Cashier?.DisplayName ?? string.Empty,
                s.OpenedAt,
                Math.Round((now - s.OpenedAt).TotalHours, 1)))
            .ToList();

        return Result<IReadOnlyList<StaleShiftDto>>.Success(dtos);
    }

    public async Task<Result<ShiftCloseSummaryDto>> Handle(GetShiftCloseSummaryQuery request, CancellationToken ct)
    {
        var shift = await shifts.Query()
            .AsNoTracking()
            .Include(s => s.Cashier)
            .FirstOrDefaultAsync(s => s.Id == request.ShiftId && s.Status == ShiftStatus.Open, ct);

        if (shift is null)
        {
            return Result<ShiftCloseSummaryDto>.Failure("الوردية غير موجودة أو مغلقة بالفعل.");
        }

        var defaultsResult = await accountDefaults.GetAsync(ct);
        if (!defaultsResult.IsSuccess || defaultsResult.Value is null)
        {
            return Result<ShiftCloseSummaryDto>.Failure("لا يوجد حساب خزنة افتراضي — تأكد من إعدادات الحسابات.");
        }

        var cashAccountId = defaultsResult.Value.CashId;
        var to = shift.ClosedAt ?? DateTime.Now;

        var lines = await journalEntries.Query()
            .AsNoTracking()
            .Where(e => !e.IsDeleted && e.IsPosted && e.PostingDate >= shift.OpenedAt && e.PostingDate <= to)
            .SelectMany(e => e.Lines, (e, l) => new { e, l })
            .Where(x => x.l.AccountId == cashAccountId)
            .OrderBy(x => x.e.PostingDate)
            .ThenBy(x => x.e.Number)
            .Select(x => new
            {
                x.l.Id,
                x.e.PostingDate,
                Reference = x.e.SourceNumber ?? x.e.Number,
                x.e.Description,
                x.l.Debit,
                x.l.Credit
            })
            .ToListAsync(ct);

        var rows = new List<TreasuryMovementRowDto>(lines.Count);
        var running = 0m;
        foreach (var l in lines)
        {
            rows.Add(new TreasuryMovementRowDto(l.Id, l.PostingDate, l.Reference, l.Description, l.Debit, l.Credit, running));
            running += l.Debit - l.Credit;
        }

        // نفس المصدر الوحيد — مفيش حساب تاني هنا.
        var cash = await Cash.CalculateAsync(shift, ct);

        return Result<ShiftCloseSummaryDto>.Success(new ShiftCloseSummaryDto(
            shift.Id,
            shift.Cashier?.DisplayName ?? string.Empty,
            shift.OpenedAt,
            cash.OpeningBalance,
            cash.ExpectedCash,
            cash.InTotal,
            cash.OutTotal,
            rows));
    }

    public async Task<Result<ShiftHandoverDto>> Handle(GetShiftHandoverQuery request, CancellationToken ct)
    {
        var shift = await shifts.Query()
            .AsNoTracking()
            .Include(s => s.Cashier)
            .FirstOrDefaultAsync(s => s.Id == request.ShiftId && !s.IsDeleted, ct);

        if (shift is null)
        {
            return Result<ShiftHandoverDto>.Failure("الوردية غير موجودة.");
        }

        var invoices = await salesInvoices.Query()
            .AsNoTracking()
            .Where(i => i.CashierShiftId == shift.Id && !i.IsDeleted)
            .Select(i => new { i.Total })
            .ToListAsync(ct);

        // المرتجعات مش مربوطة برقم الوردية، فبنحسبها في نافذة وقت الوردية.
        var windowEnd = shift.ClosedAt ?? DateTime.Now;
        var returnsTotal = await salesReturns.Query()
            .AsNoTracking()
            .Where(r => !r.IsDeleted && r.ReturnDate >= shift.OpenedAt && r.ReturnDate <= windowEnd)
            .SumAsync(r => (decimal?)r.Total, ct) ?? 0m;

        var expensesTotal = await expenses.Query()
            .AsNoTracking()
            .Where(e => e.CashierShiftId == shift.Id && !e.IsDeleted)
            .SumAsync(e => (decimal?)e.Amount, ct) ?? 0m;

        var paymentsTotal = await customerPayments.Query()
            .AsNoTracking()
            .Where(p => p.CashierShiftId == shift.Id && !p.IsDeleted)
            .SumAsync(p => (decimal?)p.Amount, ct) ?? 0m;

        var expected = (await Cash.CalculateAsync(shift, ct)).ExpectedCash;

        return Result<ShiftHandoverDto>.Success(new ShiftHandoverDto(
            shift.Id,
            shift.UserId,
            shift.Cashier?.DisplayName ?? string.Empty,
            shift.OpenedAt,
            shift.ClosedAt,
            shift.Status,
            shift.OpeningBalance,
            invoices.Count,
            invoices.Sum(i => i.Total),
            returnsTotal,
            expensesTotal,
            paymentsTotal,
            expected,
            shift.CountedCash,
            shift.Difference,
            shift.DifferenceReason,
            shift.ForceClosedBy,
            shift.Notes,
            []));
    }

}
