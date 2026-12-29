using CleverSys.Domain.Entities;
using CleverSys.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.IntegrationTests;

/// <summary>
/// قاعدة البيانات نفسها: كل الهجرات مطبقة على قاعدة فاضية، مفيش هجرة معلّقة
/// (يعني الموديل والهجرات متطابقين)، والبيانات الأساسية اللي التطبيق بيعتمد عليها موجودة.
/// </summary>
[Collection("db")]
public sealed class DatabaseMigrationTests(TestFixture fixture)
{
    [Fact]
    public async Task AllMigrations_AreApplied_AndNoneArePending()
    {
        using var scope = fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var applied = await db.Database.GetAppliedMigrationsAsync();
        var pending = await db.Database.GetPendingMigrationsAsync();

        Assert.NotEmpty(applied);
        // هجرة معلّقة = الموديل اتغيّر والهجرة مااتعملتش (أو snapshot مش متحدّث).
        Assert.Empty(pending);
    }

    [Fact]
    public async Task SeedData_AdminUserFinanceDefaultsAndWarehouseExist()
    {
        using var scope = fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.True(await db.Users.AnyAsync(u => u.Username == "admin"));

        var defaults = await db.FinanceDefaults.AsNoTracking().FirstOrDefaultAsync();
        Assert.NotNull(defaults);
        Assert.NotNull(defaults!.CashAccountId);
        Assert.NotNull(defaults.InventoryAccountId);
        Assert.NotNull(defaults.CogsAccountId);
        Assert.NotNull(defaults.RevenueAccountId);

        Assert.True(await db.Warehouses.AnyAsync());
        Assert.True(await db.Accounts.AnyAsync(a => !a.IsDeleted));
    }

    [Fact]
    public async Task EveryTable_HasNoDanglingForeignKey_OnCriticalRelations()
    {
        using var scope = fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // الطبقات والاستهلاكات مربوطة بـ RESTRICT — أي صف يتيم بيكسر المسح والحذف.
        var orphanLayers = await db.InventoryCostLayers
            .Where(l => !db.Items.Any(i => i.Id == l.ItemId))
            .CountAsync();
        Assert.Equal(0, orphanLayers);

        var orphanConsumptions = await db.InventoryCostConsumptions
            .Where(c => !db.InventoryCostLayers.Any(l => l.Id == c.LayerId))
            .CountAsync();
        Assert.Equal(0, orphanConsumptions);
    }
}
