using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.IntegrationTests;

internal static class IntegrationTestHelpers
{
    public static async Task<(Guid ItemId, Guid ItemUnitId)> CreateItemAsync(IServiceScope scope, string code)
    {
        var items = scope.ServiceProvider.GetRequiredService<IRepository<Item>>();
        var units = scope.ServiceProvider.GetRequiredService<IRepository<UnitOfMeasure>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var piece = await units.Query().FirstAsync(u => u.Name == "قطعة");
        var item = Item.Create(code, $"صنف {code}", 10m, 100m);
        item.AddUnit(piece.Id, 1, 10m, 100m);
        items.Add(item);
        await unitOfWork.SaveChangesAsync();

        return (item.Id, item.Units.First().Id);
    }
}