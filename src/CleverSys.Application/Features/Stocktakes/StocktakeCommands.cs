using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.InventoryAdjustments;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Stocktakes;

/// <summary>بدء جلسة جرد على مخزن — الجلسة بتبدأ «جاري العد» وبتاخد رقمها من سلسلة الجرد.</summary>
public sealed record StartStocktakeCommand(Guid WarehouseId, string? Notes = null)
    : IRequest<Result<StocktakeDto>>;

/// <summary>تسجيل عدّ صنف في الجلسة — الكمية اللي العامل شافها على الرف.</summary>
public sealed record RecordStocktakeCountCommand(Guid StocktakeId, Guid ItemId, decimal CountedQuantity)
    : IRequest<Result<StocktakeDto>>;

/// <summary>تسليم الجلسة للمالك.</summary>
public sealed record SubmitStocktakeCommand(Guid StocktakeId) : IRequest<Result<StocktakeDto>>;

/// <summary>
/// اعتماد المالك: الفروق بتتحول لتسويات مخزون (زيادة/عجز)، والسبب إلزامي لو فيه فرق.
/// </summary>
public sealed record ApproveStocktakeCommand(Guid StocktakeId, string? Reason)
    : IRequest<Result<StocktakeDto>>;

internal static class StocktakeLoader
{
    public static async Task<(StocktakeSession? Session, Dictionary<Guid, (string? Code, string? Name)> Items, string? Warehouse)> LoadAsync(
        IRepository<StocktakeSession> sessions,
        IRepository<Item> items,
        CancellationToken ct,
        Guid id)
    {
        var session = await sessions.Query()
            .Include(s => s.Lines)
            .Include(s => s.Warehouse)
            .FirstOrDefaultAsync(s => s.Id == id && !s.IsDeleted, ct);

        if (session is null)
        {
            return (null, [], null);
        }

        var itemIds = session.Lines.Select(l => l.ItemId).ToList();
        var lookup = await items.Query()
            .AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.Code, i.Name })
            .ToListAsync(ct);

        return (
            session,
            lookup.ToDictionary(i => i.Id, i => ((string?)i.Code, (string?)i.Name)),
            session.Warehouse?.Name);
    }
}

public sealed class StartStocktakeCommandValidator : AbstractValidator<StartStocktakeCommand>
{
    public StartStocktakeCommandValidator()
    {
        RuleFor(x => x.WarehouseId).NotEmpty().WithMessage("مخزن الجرد مطلوب.");
    }
}

public sealed class StartStocktakeCommandHandler(
    IRepository<StocktakeSession> sessions,
    IRepository<Warehouse> warehouses,
    IUnitOfWork unitOfWork,
    INumberGenerator numbers)
    : IRequestHandler<StartStocktakeCommand, Result<StocktakeDto>>
{
    public async Task<Result<StocktakeDto>> Handle(StartStocktakeCommand request, CancellationToken ct)
    {
        var warehouse = await warehouses.Query()
            .AsNoTracking()
            .FirstOrDefaultAsync(w => w.Id == request.WarehouseId && !w.IsDeleted, ct);

        if (warehouse is null)
        {
            return Result<StocktakeDto>.Failure("المخزن غير موجود.");
        }

        var number = await numbers.NextAsync(NumberSeries.Stocktake, ct);
        var session = StocktakeSession.Create(number, request.WarehouseId, request.Notes);

        sessions.Add(session);
        await unitOfWork.SaveChangesAsync(ct);

        return Result<StocktakeDto>.Success(
            StocktakeMapper.ToDto(session, [], warehouse.Name));
    }
}

public sealed class RecordStocktakeCountCommandHandler(
    IRepository<StocktakeSession> sessions,
    IRepository<Item> items,
    IRepository<ItemWarehouseStock> stocks,
    IUnitOfWork unitOfWork)
    : IRequestHandler<RecordStocktakeCountCommand, Result<StocktakeDto>>
{
    public async Task<Result<StocktakeDto>> Handle(RecordStocktakeCountCommand request, CancellationToken ct)
    {
        var (session, _, warehouseName) = await StocktakeLoader.LoadAsync(sessions, items, ct, request.StocktakeId);
        if (session is null)
        {
            return Result<StocktakeDto>.Failure("جلسة الجرد غير موجودة.");
        }

        var item = await items.Query()
            .AsNoTracking()
            .FirstOrDefaultAsync(i => i.Id == request.ItemId && !i.IsDeleted, ct);

        if (item is null)
        {
            return Result<StocktakeDto>.Failure("الصنف غير موجود.");
        }

        var systemQuantity = await stocks.Query()
            .AsNoTracking()
            .Where(s => s.ItemId == request.ItemId && s.WarehouseId == session.WarehouseId)
            .Select(s => (decimal?)s.Quantity)
            .FirstOrDefaultAsync(ct) ?? 0m;

        try
        {
            session.RecordCount(request.ItemId, systemQuantity, request.CountedQuantity);
        }
        catch (Exception ex) when (ex is ArgumentOutOfRangeException or InvalidOperationException)
        {
            return Result<StocktakeDto>.Failure(ex.Message);
        }

        await unitOfWork.SaveChangesAsync(ct);

        var (updated, lookup, name) = await StocktakeLoader.LoadAsync(sessions, items, ct, request.StocktakeId);
        return Result<StocktakeDto>.Success(
            StocktakeMapper.ToDto(updated!, lookup, name ?? warehouseName));
    }
}

public sealed class SubmitStocktakeCommandHandler(
    IRepository<StocktakeSession> sessions,
    IRepository<Item> items,
    IUnitOfWork unitOfWork)
    : IRequestHandler<SubmitStocktakeCommand, Result<StocktakeDto>>
{
    public async Task<Result<StocktakeDto>> Handle(SubmitStocktakeCommand request, CancellationToken ct)
    {
        var (session, _, warehouseName) = await StocktakeLoader.LoadAsync(sessions, items, ct, request.StocktakeId);
        if (session is null)
        {
            return Result<StocktakeDto>.Failure("جلسة الجرد غير موجودة.");
        }

        try
        {
            session.Submit();
        }
        catch (InvalidOperationException ex)
        {
            return Result<StocktakeDto>.Failure(ex.Message);
        }

        await unitOfWork.SaveChangesAsync(ct);

        var (updated, lookup, name) = await StocktakeLoader.LoadAsync(sessions, items, ct, request.StocktakeId);
        return Result<StocktakeDto>.Success(StocktakeMapper.ToDto(updated!, lookup, name ?? warehouseName));
    }
}

public sealed class ApproveStocktakeCommandHandler(
    IRepository<StocktakeSession> sessions,
    IRepository<Item> items,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IMediator mediator)
    : IRequestHandler<ApproveStocktakeCommand, Result<StocktakeDto>>
{
    public async Task<Result<StocktakeDto>> Handle(ApproveStocktakeCommand request, CancellationToken ct)
    {
        if (!currentUser.IsAuthenticated || currentUser.UserId is not { } userId)
        {
            return Result<StocktakeDto>.Failure("يجب تسجيل الدخول أولاً.");
        }

        var (session, _, warehouseName) = await StocktakeLoader.LoadAsync(sessions, items, ct, request.StocktakeId);
        if (session is null)
        {
            return Result<StocktakeDto>.Failure("جلسة الجرد غير موجودة.");
        }

        // التحقق قبل أي ترحيل: الاعتماد لازم يكون على جلسة مستنية اعتماد،
        // والسبب إلزامي لو فيه فرق — عشان مايتعملش ترحيل ويتلغى بعدين.
        if (session.Status != StocktakeStatus.PendingApproval)
        {
            return Result<StocktakeDto>.Failure("الجلسة مش مستنية اعتماد — سلّمها الأول.");
        }

        if (session.HasVariance && string.IsNullOrWhiteSpace(request.Reason))
        {
            return Result<StocktakeDto>.Failure("في فرق بين العد ورصيد النظام — سبب الاعتماد إلزامي.");
        }

        // الفروق بتتحول لتسويات مخزون قبل الاعتماد — نفس أمر التسوية الموجود،
        // عشان الحركة والترحيل المحاسبي يبقوا زي أي تسوية تانية.
        var increases = session.Lines.Where(l => l.Variance > 0).ToList();
        var shortages = session.Lines.Where(l => l.Variance < 0).ToList();

        if (increases.Count > 0)
        {
            var result = await mediator.Send(
                new CreateInventoryAdjustmentCommand(
                    session.WarehouseId,
                    DateTime.Now,
                    StockMovementType.PositiveAdjustment,
                    $"جرد {session.Number}: زيادة",
                    increases.Select(l => new InventoryAdjustmentLineRequest(l.ItemId, l.Variance)).ToList()),
                ct);

            if (!result.IsSuccess)
            {
                return Result<StocktakeDto>.Failure(result.Error);
            }
        }

        if (shortages.Count > 0)
        {
            var result = await mediator.Send(
                new CreateInventoryAdjustmentCommand(
                    session.WarehouseId,
                    DateTime.Now,
                    StockMovementType.NegativeAdjustment,
                    $"جرد {session.Number}: عجز",
                    shortages.Select(l => new InventoryAdjustmentLineRequest(l.ItemId, Math.Abs(l.Variance))).ToList()),
                ct);

            if (!result.IsSuccess)
            {
                return Result<StocktakeDto>.Failure(result.Error);
            }
        }

        try
        {
            session.Approve(userId, request.Reason);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            return Result<StocktakeDto>.Failure(ex.Message);
        }

        await unitOfWork.SaveChangesAsync(ct);

        var (updated, lookup, name) = await StocktakeLoader.LoadAsync(sessions, items, ct, request.StocktakeId);
        return Result<StocktakeDto>.Success(StocktakeMapper.ToDto(updated!, lookup, name ?? warehouseName));
    }
}
