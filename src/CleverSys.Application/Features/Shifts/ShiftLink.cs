using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Shifts;

/// <summary>
/// ربط حركة الكاش بالوردية اللي الدرج بيتحرك فيها.
/// أي command بيطلّع أو يدخّل نقدية وهو مش مربوط بوردية، بيستخدم الدالة دي
/// عشان الوردية تعرف الحركة والإقفال ما يطلعش زيادة وهمية.
/// </summary>
public static class ShiftLink
{
    public static async Task<Guid?> OpenShiftIdAsync(
        IRepository<CashierShift> shifts,
        ICurrentUser currentUser,
        CancellationToken ct = default)
    {
        if (!currentUser.UserId.HasValue)
        {
            return null;
        }

        var userId = currentUser.UserId.Value;

        var shift = await shifts.Query()
            .AsNoTracking()
            .Where(s => !s.IsDeleted && s.UserId == userId && s.Status == ShiftStatus.Open)
            .OrderByDescending(s => s.OpenedAt)
            .FirstOrDefaultAsync(ct);

        return shift?.Id;
    }
}
