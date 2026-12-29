using CleverSys.Api.Contracts;
using CleverSys.Api.Security;
using CleverSys.Api.Storage;
using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Expenses;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Domain.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Api.Endpoints;

/// <summary>
/// مصروف من الموبايل: الكاشير يسجّل بحد ٥٠٠ جنيه للسجل الواحد (قرار الخطة)،
/// وصاحب المحل والمدير من غير حد. صورة الإيصال اختيارية ومحفوظة على جهاز الخدمة.
/// كل سجل بيمشي على نفس أمر المصروف في البرنامج — مفيش ترحيل تاني هنا.
/// </summary>
public static class ExpenseEndpoints
{
    public static IEndpointRouteBuilder MapExpenseEndpoints(this IEndpointRouteBuilder app)
    {
        var expenses = app.MapGroup("/api/expenses")
            .AddEndpointFilter<ApiAuthFilter>()
            // الكاشير مسموح له (QuickSale) بحد ٥٠٠، والملك/المدير بصلاحية المصاريف.
            .AddEndpointFilter(new RequirePermissionFilter(SystemPermission.Expenses, SystemPermission.QuickSale));

        // ١) أنواع المصروفات لشاشة الاختيار
        expenses.MapGet("/types", async (IRepository<ExpenseType> types, CancellationToken ct) =>
        {
            var items = await types.Query()
                .AsNoTracking()
                .Where(t => !t.IsDeleted && t.IsActive)
                .OrderBy(t => t.Name)
                .Select(t => new ExpenseTypeItem(t.Id, t.Name))
                .ToListAsync(ct);

            return Results.Ok(items);
        });

        // ٢) تسجيل مصروف — الكاشير بحد ٥٠٠، والملك والمدير من غير حد
        expenses.MapPost("/", async (
            MobileExpenseRequest body,
            IMediator mediator,
            ICurrentUser user,
            IRepository<CashierShift> shifts,
            CancellationToken ct) =>
        {
            if (body.Amount <= 0m)
            {
                return ApiResponses.Failure("المبلغ لازم يكون أكبر من صفر.");
            }

            if (user.Role == UserRole.Cashier && ExpenseLimitRules.IsOverCashierLimit(body.Amount))
            {
                return ApiResponses.Failure(ExpenseLimitRules.CashierLimitMessage(body.Amount));
            }

            // الكاشير بيسجّل على ورديته المفتوحة — مفيش وردية يعني مفيش مصروف.
            Guid? shiftId = null;
            if (user.UserId is { } userId)
            {
                var openShift = await shifts.Query()
                    .AsNoTracking()
                    .Where(s => !s.IsDeleted && s.Status == ShiftStatus.Open && s.UserId == userId)
                    .OrderByDescending(s => s.OpenedAt)
                    .Select(s => (Guid?)s.Id)
                    .FirstOrDefaultAsync(ct);

                if (user.Role == UserRole.Cashier && openShift is null)
                {
                    return ApiResponses.Failure("افتح وردية الأول — مفيش مصروف من غير وردية.");
                }

                shiftId = openShift;
            }

            var result = await mediator.Send(
                new CreateExpenseCommand(
                    body.ExpenseTypeId,
                    body.ExpenseDate?.Date ?? DateTime.Today,
                    decimal.Round(body.Amount, 2),
                    body.Description,
                    body.ReceiptNumber,
                    shiftId,
                    user.UserId),
                ct);

            return result.IsSuccess && result.Value is not null
                ? Results.Ok(new MobileExpenseResult(
                    result.Value.Id,
                    result.Value.ExpenseTypeName,
                    result.Value.ExpenseDate,
                    result.Value.Amount,
                    result.Value.Description,
                    result.Value.ReceiptNumber,
                    HasReceipt: false))
                : ApiResponses.Failure(result.Error);
        });

        // ٣) رفع صورة الإيصال على المصروف
        expenses.MapPost("/{id:guid}/receipt", async (
            Guid id,
            HttpRequest http,
            IRepository<Expense> expensesRepo,
            IUnitOfWork unitOfWork,
            ReceiptImageStore store,
            CancellationToken ct) =>
        {
            if (!http.HasFormContentType)
            {
                return ApiResponses.Failure("ارفع الصورة كـ multipart/form-data في الحقل file.");
            }

            var form = await http.ReadFormAsync(ct);
            var file = form.Files.GetFile("file") ?? form.Files.FirstOrDefault();
            if (file is null || file.Length == 0)
            {
                return ApiResponses.Failure("مفيش صورة مرفوعة.");
            }

            if (file.Length > ReceiptImageStore.MaxBytes)
            {
                return ApiResponses.Failure("حجم الصورة أكبر من ٥ ميجا — صوّرها بجودة أقل.");
            }

            if (!ReceiptImageStore.IsAllowedContentType(file.ContentType))
            {
                return ApiResponses.Failure("الصورة لازم تكون JPG أو PNG أو WEBP.");
            }

            var expense = await expensesRepo.Query()
                .FirstOrDefaultAsync(e => e.Id == id && !e.IsDeleted, ct);

            if (expense is null)
            {
                return ApiResponses.NotFound("المصروف غير موجود.");
            }

            await using var stream = file.OpenReadStream();
            var storedName = await store.SaveAsync(expense.Id, file.ContentType, stream, ct);
            expense.AttachReceipt(storedName, file.ContentType);
            await unitOfWork.SaveChangesAsync(ct);

            return Results.Ok(new { expenseId = expense.Id, hasReceipt = true });
        });

        // ٤) قراءة صورة الإيصال
        expenses.MapGet("/{id:guid}/receipt", async (
            Guid id,
            IRepository<Expense> expensesRepo,
            ReceiptImageStore store,
            CancellationToken ct) =>
        {
            var expense = await expensesRepo.Query()
                .AsNoTracking()
                .Where(e => e.Id == id && !e.IsDeleted)
                .Select(e => new { e.ReceiptImagePath, e.ReceiptImageContentType })
                .FirstOrDefaultAsync(ct);

            if (expense?.ReceiptImagePath is null)
            {
                return ApiResponses.NotFound("المصروف ده مفيهوش صورة إيصال.");
            }

            var bytes = await store.ReadAsync(expense.ReceiptImagePath, ct);
            if (bytes is null)
            {
                return ApiResponses.NotFound("ملف الصورة مش موجود على الخدمة.");
            }

            return Results.File(bytes, expense.ReceiptImageContentType ?? "image/jpeg");
        });

        return app;
    }
}

/// <summary>عنصر نوع مصروف في شاشة الاختيار.</summary>
public sealed record ExpenseTypeItem(Guid Id, string Name);
