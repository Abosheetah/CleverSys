using CleverSys.Domain.Enums;

namespace CleverSys.Application.Features.Shifts;

/// <summary>
/// قاعدة ملكية الوردية: صاحب المحل والمدير يبيعوا على أي وردية مفتوحة،
/// وأي حد تاني بيبيع على ورديته هو بس. القاعدة دي بتتفحص على السيرفر كمان،
/// مش في التطبيق بس، عشان ما تتخطاش بطلب مباشر على الخدمة.
/// </summary>
public static class ShiftOwnershipPolicy
{
    /// <summary>صاحب المحل والمدير مسموح لهم يستخدموا أي وردية مفتوحة.</summary>
    public static bool CanUseAnyShift(UserRole? role) => role is UserRole.Admin or UserRole.Manager;

    /// <summary>
    /// سبب رفض البيع بسبب ملكية الوردية، أو null لو البيع مسموح.
    /// الكاشير بيترفض لو فيه وردية مفتوحة على اسم مستخدم تاني — حتى لو عنده وردية هو كمان.
    /// </summary>
    public static string? ForeignShiftBlockReason(
        UserRole? role,
        Guid currentUserId,
        IReadOnlyList<ShiftDto>? openShifts)
    {
        if (CanUseAnyShift(role) || openShifts is null || openShifts.Count == 0)
        {
            return null;
        }

        var foreign = openShifts.FirstOrDefault(s => s.UserId != currentUserId);
        return foreign is null ? null : ForeignShiftMessage(foreign.CashierName);
    }

    /// <summary>رسالة الرفض اللي تظهر للكاشير لما الوردية المفتوحة تكون على اسم حد تاني.</summary>
    public static string ForeignShiftMessage(string? cashierName) =>
        $"الوردية المفتوحة على اسم {cashierName} — لازم تسجّل الدخول من حساب صاحب الوردية.";
}
