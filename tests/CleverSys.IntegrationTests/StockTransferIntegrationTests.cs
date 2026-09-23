using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.StockTransfers;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.IntegrationTests;

[Collection("db")]
public sealed class StockTransferIntegrationTests(TestFixture fixture)
{
    [Fact]
    public async Task DraftSendReceive_MovesStockAndRecordsMovements()
    {
        var setup = await SetupAsync("FLOW");
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var created = await sender.Send(new CreateStockTransferCommand(
            setup.FromWarehouseId,
            setup.ToWarehouseId,
            "اختبار التدفق",
            [new StockTransferLineRequest(setup.ItemId, 5m)]));
        Assert.True(created.IsSuccess, created.Error);
        Assert.Equal(StockTransferStatus.Draft, created.Value!.Status);

        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(20m, await StockQuantityAsync(context, setup.ItemId, setup.FromWarehouseId));

        var sent = await sender.Send(new SendStockTransferCommand(created.Value!.Id));
        Assert.True(sent.IsSuccess, sent.Error);
        Assert.Equal(StockTransferStatus.Sent, sent.Value!.Status);
        Assert.Equal(15m, await StockQuantityAsync(context, setup.ItemId, setup.FromWarehouseId));

        var received = await sender.Send(new ReceiveStockTransferCommand(created.Value!.Id));
        Assert.True(received.IsSuccess, received.Error);
        Assert.Equal(StockTransferStatus.Received, received.Value!.Status);
        Assert.Equal(5m, await StockQuantityAsync(context, setup.ItemId, setup.ToWarehouseId));

        var movements = await context.StockMovements.AsNoTracking()
            .Where(m => m.Reference == created.Value!.Number)
            .ToListAsync();
        Assert.Equal(2, movements.Count);
        Assert.Contains(movements, m => m.MovementType == StockMovementType.TransferOut);
        Assert.Contains(movements, m => m.MovementType == StockMovementType.TransferIn);
    }

    [Fact]
    public async Task CancelSentTransfer_RestoresSourceStock()
    {
        var setup = await SetupAsync("CANCEL");
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var created = await CreateTransferAsync(sender, setup, 7m);
        var sent = await sender.Send(new SendStockTransferCommand(created.Id));
        Assert.True(sent.IsSuccess, sent.Error);
        Assert.Equal(13m, await StockQuantityAsync(context, setup.ItemId, setup.FromWarehouseId));

        var cancelled = await sender.Send(new CancelStockTransferCommand(created.Id));
        Assert.True(cancelled.IsSuccess, cancelled.Error);
        Assert.Equal(StockTransferStatus.Cancelled, cancelled.Value!.Status);
        Assert.Equal(20m, await StockQuantityAsync(context, setup.ItemId, setup.FromWarehouseId));
    }

    [Fact]
    public async Task ConcurrentSend_AppliesStockOnlyOnce()
    {
        var setup = await SetupAsync("RACE");
        using var setupScope = fixture.CreateScope();
        var setupSender = setupScope.ServiceProvider.GetRequiredService<ISender>();
        var transfer = await CreateTransferAsync(setupSender, setup, 5m);

        var tasks = Enumerable.Range(0, 2).Select(_ => SendAsync(transfer.Id));
        var results = await Task.WhenAll(tasks);

        Assert.Single(results, r => r.IsSuccess);
        Assert.Single(results, r => !r.IsSuccess);
        using var verifyScope = fixture.CreateScope();
        var context = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(15m, await StockQuantityAsync(context, setup.ItemId, setup.FromWarehouseId));
    }

    [Fact]
    public async Task ConcurrentSendsOnDifferentTransfers_DoNotLoseStockUpdate()
    {
        var setup = await SetupAsync("RACE-DISTINCT");
        using var setupScope = fixture.CreateScope();
        var setupSender = setupScope.ServiceProvider.GetRequiredService<ISender>();
        var first = await CreateTransferAsync(setupSender, setup, 8m);
        var second = await CreateTransferAsync(setupSender, setup, 8m);

        var results = await Task.WhenAll(SendAsync(first.Id), SendAsync(second.Id));

        Assert.All(results, result => Assert.True(result.IsSuccess, result.Error));
        using var verifyScope = fixture.CreateScope();
        var context = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(4m, await StockQuantityAsync(context, setup.ItemId, setup.FromWarehouseId));
        Assert.Equal(2, await context.StockMovements.CountAsync(m => m.Reference == first.Number || m.Reference == second.Number));
    }

    [Fact]
    public async Task StockWarehouseUniqueIndex_RejectsDuplicateBalance()
    {
        var setup = await SetupAsync("INDEX");
        using var scope = fixture.CreateScope();
        var stocks = scope.ServiceProvider.GetRequiredService<IRepository<ItemWarehouseStock>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        stocks.Add(ItemWarehouseStock.Create(setup.ItemId, setup.FromWarehouseId, 1m));

        await Assert.ThrowsAsync<DbUpdateException>(() => unitOfWork.SaveChangesAsync());
        unitOfWork.ClearChanges();
    }

    [Fact]
    public async Task CreateWithDuplicateItem_IsRejected()
    {
        var setup = await SetupAsync("DUPLICATE");
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var result = await sender.Send(new CreateStockTransferCommand(
            setup.FromWarehouseId,
            setup.ToWarehouseId,
            null,
            [
                new StockTransferLineRequest(setup.ItemId, 2m),
                new StockTransferLineRequest(setup.ItemId, 3m),
            ]));

        Assert.False(result.IsSuccess);
        Assert.Contains("لا يمكن تكرار الصنف", result.Error);
    }

    private async Task<TransferSetup> SetupAsync(string suffix)
    {
        using var scope = fixture.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var warehouses = scope.ServiceProvider.GetRequiredService<IRepository<Warehouse>>();
        var items = scope.ServiceProvider.GetRequiredService<IRepository<Item>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var token = Guid.NewGuid().ToString("N")[..8];

        var from = Warehouse.Create($"TR-{suffix}-{token}", $"مخزن المصدر {suffix}");
        var to = Warehouse.Create($"TR-{suffix}-{token}-D", $"مخزن الوجهة {suffix}");
        warehouses.Add(from);
        warehouses.Add(to);

        var item = Item.Create($"TR-{suffix}-{token}", $"صنف تحويل {suffix}", 10m, 20m);
        item.AddStock(from.Id, openingQuantity: 20m);
        items.Add(item);
        await unitOfWork.SaveChangesAsync();

        return new TransferSetup(from.Id, to.Id, item.Id);
    }

    private static async Task<StockTransferDto> CreateTransferAsync(
        ISender sender,
        TransferSetup setup,
        decimal quantity)
    {
        var result = await sender.Send(new CreateStockTransferCommand(
            setup.FromWarehouseId,
            setup.ToWarehouseId,
            null,
            [new StockTransferLineRequest(setup.ItemId, quantity)]));
        Assert.True(result.IsSuccess, result.Error);
        return result.Value!;
    }

    private async Task<CleverSys.Shared.Result<StockTransferDto>> SendAsync(Guid id)
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        return await sender.Send(new SendStockTransferCommand(id));
    }

    private static Task<decimal> StockQuantityAsync(AppDbContext context, Guid itemId, Guid warehouseId) =>
        context.ItemWarehouseStocks.AsNoTracking()
            .Where(s => s.ItemId == itemId && s.WarehouseId == warehouseId)
            .Select(s => s.Quantity)
            .SingleAsync();

    private sealed record TransferSetup(Guid FromWarehouseId, Guid ToWarehouseId, Guid ItemId);
}
