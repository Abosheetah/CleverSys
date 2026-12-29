using CleverSys.Domain.Enums;

namespace CleverSys.Api.Contracts;

/// <summary>معلومات الإصدار — بتظهر في /api/health و /.</summary>
public static class ApiInfo
{
    public static string Version =>
        typeof(ApiInfo).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";
}

/// <summary>أسماء عربية للأدوار تظهر في شاشة دخول الموبايل.</summary>
public static class ApiRoles
{
    public static string Label(UserRole role) => role switch
    {
        UserRole.Admin => "صاحب المحل",
        UserRole.Manager => "مدير",
        UserRole.Cashier => "كاشير",
        UserRole.Viewer => "مشاهدة",
        _ => role.ToString(),
    };
}

/// <summary>شكل رسالة الخطأ الموحد لكل النقاط.</summary>
public sealed record ApiError(string Error, string? Detail = null);

/// <summary>
/// طلب الدخول: يا إما اسم المستخدم وكلمة المرور (صاحب المحل والمدير)،
/// يا إما الموظف المختار من القائمة ورقمه السري (الكاشير).
/// </summary>
public sealed record LoginRequest(
    string? Username,
    string? Password,
    Guid? UserId,
    string? Pin,
    string? DeviceId = null,
    string? DeviceName = null,
    string? Platform = null);

public sealed record ApiUserDto(
    Guid Id,
    string Username,
    string DisplayName,
    string Role,
    long PermissionFlags,
    long EffectivePermissions);

/// <summary>موظف في شاشة الدخول — بدون أي بيانات حساسة، والاسم والدور بس.</summary>
public sealed record ApiLoginUserDto(Guid Id, string DisplayName, string Role, string RoleLabel);

public sealed record LoginUsersResponse(IReadOnlyList<ApiLoginUserDto> Users);

public sealed record LoginResponse(string Token, DateTime ExpiresAtUtc, ApiUserDto User, Guid SessionId);

public sealed record HealthResponse(string Status, string Database, DateTime ServerTimeUtc, string Version, string? Detail = null);

/// <summary>فتح وردية من الموبايل برصيد البداية.</summary>
public sealed record OpenShiftRequest(decimal OpeningBalance);

/// <summary>إقفال الوردية بالنقدية المعدودة والملاحظات.</summary>
public sealed record CloseShiftRequest(decimal CountedCash, string? Notes, string? DifferenceReason = null);

/// <summary>شكل الوردية في ردود الخدمة — الحالة كنص عشان التطبيق يقراها من غير أرقام.</summary>
public sealed record ApiShiftDto(
    Guid Id,
    Guid UserId,
    string CashierName,
    DateTime OpenedAt,
    decimal OpeningBalance,
    DateTime? ClosedAt,
    decimal ExpectedCash,
    decimal? CountedCash,
    decimal? Difference,
    string Status,
    string StatusLabel,
    string? Notes);

/// <summary>وردية منسية: لسه مفتوحة بعد حد الساعات — تنبيه لصاحب المحل/المدير.</summary>
public sealed record ApiStaleShiftDto(
    Guid ShiftId,
    Guid UserId,
    string CashierName,
    DateTime OpenedAt,
    double HoursOpen);

/// <summary>ملخص الإقفال: المتوقع، الوارد، الصادر، وحركات الخزنة.</summary>
public sealed record ApiShiftCloseSummary(
    Guid ShiftId,
    string CashierName,
    DateTime OpenedAt,
    decimal OpeningBalance,
    decimal ExpectedCash,
    decimal InTotal,
    decimal OutTotal,
    IReadOnlyList<ApiShiftMovement> Rows);

public sealed record ApiShiftMovement(
    DateTime PostingDate,
    string Reference,
    string? Description,
    decimal InAmount,
    decimal OutAmount,
    decimal RunningBalance);

/// <summary>جهاز داخل على النظام — صاحب المحل بيشوفه ويقدر يقفله.</summary>
public sealed record MobileSessionDto(
    Guid Id,
    Guid UserId,
    string UserName,
    string DeviceId,
    string DeviceName,
    string Platform,
    DateTime CreatedAtUtc,
    DateTime LastSeenAtUtc,
    bool IsCurrent);

/// <summary>طلب تسجيل مصروف من الموبايل. صورة الإيصال بترفع بعد كده على /api/expenses/{id}/receipt.</summary>
public sealed record MobileExpenseRequest(
    Guid ExpenseTypeId,
    decimal Amount,
    DateTime? ExpenseDate = null,
    string? Description = null,
    string? ReceiptNumber = null);

/// <summary>رد تسجيل المصروف من الموبايل.</summary>
public sealed record MobileExpenseResult(
    Guid Id,
    string ExpenseTypeName,
    DateTime ExpenseDate,
    decimal Amount,
    string? Description,
    string? ReceiptNumber,
    bool HasReceipt);
