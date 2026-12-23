using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Shifts;

/// <summary>
/// كل الورديات المفتوحة حاليًا في النظام.
///
/// النظام بيسمح بأكتر من وردية مفتوحة في نفس الوقت (واحدة لكل مستخدم)،
/// فالمقصود بـ«الوردية الحالية» هو الوردية المفتوحة بتاعة المستخدم نفسه.
/// </summary>
public sealed record GetOpenShiftsQuery : IRequest<Result<IReadOnlyList<ShiftDto>>>;

public sealed class GetOpenShiftsQueryHandler(IRepository<CashierShift> shifts)
    : IRequestHandler<GetOpenShiftsQuery, Result<IReadOnlyList<ShiftDto>>>
{
    public async Task<Result<IReadOnlyList<ShiftDto>>> Handle(GetOpenShiftsQuery request, CancellationToken ct)
    {
        var open = await shifts.Query()
            .AsNoTracking()
            .Include(s => s.Cashier)
            .Where(s => s.Status == ShiftStatus.Open)
            .OrderBy(s => s.OpenedAt)
            .ToListAsync(ct);

        IReadOnlyList<ShiftDto> result = open
            .Select(s => ShiftMapper.ToDto(s, s.Cashier?.DisplayName ?? string.Empty))
            .ToList();

        return Result<IReadOnlyList<ShiftDto>>.Success(result);
    }
    }
