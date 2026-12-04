using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.BaseData;
using CleverSys.Application.Features.Printing;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.IntegrationTests;

/// <summary>
/// منطق الأعمال لبيانات الأساس (تصنيف/علامة/وحدة/مخزن/نوع مصروف/منطقة).
///
/// كانت هذه المعالجات الخمسة عند 0% تغطية — رغم أن المخزن والوحدة يُعتمد عليهما
/// في كل عملية مخزنية ومحاسبية لاحقة، وأن المخزن الرئيسي نفسه من هذا المسار.
/// </summary>
[Collection("db")]
public sealed class BaseDataCommandTests(TestFixture fixture)
{
    private static string Unique(string prefix) => $"{prefix}-{Guid.NewGuid():N}"[..Math.Min(prefix.Length + 9, 40)];

    // ── التصنيفات (رئيسي وفرعي) ──

    [Fact]
    public async Task CreateCategory_RootAndChild_ArePersistedWithHierarchy()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var categories = scope.ServiceProvider.GetRequiredService<IRepository<Category>>();

        var code = Unique("CAT");
        var root = await sender.Send(new CreateCategoryCommand(code, "تصنيف جذر", null));
        Assert.True(root.IsSuccess, root.Error);

        var child = await sender.Send(new CreateCategoryCommand($"{code}-SUB", "تصنيف فرعي", root.Value));
        Assert.True(child.IsSuccess, child.Error);

        var childRow = await categories.Query().AsNoTracking().FirstAsync(c => c.Id == child.Value);
        Assert.Equal(root.Value, childRow.ParentId);
        Assert.Equal("تصنيف فرعي", childRow.Name);
    }

    [Fact]
    public async Task CreateCategory_DuplicateCode_IsRejected()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var code = Unique("CATDUP");
        var first = await sender.Send(new CreateCategoryCommand(code, "أول", null));
        Assert.True(first.IsSuccess, first.Error);

        var second = await sender.Send(new CreateCategoryCommand($"  {code}  ", "ثانٍ", null));
        Assert.False(second.IsSuccess);
        Assert.Contains(code, second.Error!);
    }

    [Fact]
    public async Task CreateCategory_WithMissingParent_IsRejected()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var result = await sender.Send(new CreateCategoryCommand(Unique("ORPH"), "يتيم", Guid.NewGuid()));

        Assert.False(result.IsSuccess);
        Assert.Equal("التصنيف الأب غير موجود.", result.Error);
    }

    // ── العلامات التجارية ──

    [Fact]
    public async Task CreateBrand_TrimsInputAndPersists()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var brands = scope.ServiceProvider.GetRequiredService<IRepository<Brand>>();

        var code = Unique("BR");
        var result = await sender.Send(new CreateBrandCommand($"  {code}  ", "  علامة تجريبية  "));

        Assert.True(result.IsSuccess, result.Error);
        var stored = await brands.Query().AsNoTracking().FirstAsync(b => b.Id == result.Value);
        Assert.Equal(code, stored.Code);
        Assert.Equal("علامة تجريبية", stored.Name);
    }

    [Fact]
    public async Task CreateBrand_DuplicateCode_IsRejected()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var code = Unique("BRDUP");
        Assert.True((await sender.Send(new CreateBrandCommand(code, "أول"))).IsSuccess);

        var second = await sender.Send(new CreateBrandCommand(code, "ثانٍ"));
        Assert.False(second.IsSuccess);
        Assert.Contains(code, second.Error!);
    }

    // ── وحدات القياس ──

    [Fact]
    public async Task CreateUnitOfMeasure_WithAbbreviationAndBaseFlag_IsPersisted()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var units = scope.ServiceProvider.GetRequiredService<IRepository<UnitOfMeasure>>();

        var name = Unique("وحدة");
        var result = await sender.Send(new CreateUnitOfMeasureCommand(name, "kg", IsBaseUnit: true));

        Assert.True(result.IsSuccess, result.Error);
        var stored = await units.Query().AsNoTracking().FirstAsync(u => u.Id == result.Value);
        Assert.Equal(name, stored.Name);
        Assert.Equal("kg", stored.Abbreviation);
    }

    [Fact]
    public async Task CreateUnitOfMeasure_DuplicateName_IsRejected()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var name = Unique("وحدةمكررة");
        Assert.True((await sender.Send(new CreateUnitOfMeasureCommand(name, null, false))).IsSuccess);

        var second = await sender.Send(new CreateUnitOfMeasureCommand(name, null, false));
        Assert.False(second.IsSuccess);
        Assert.Contains(name, second.Error!);
    }

    // ── المخازن ──

    [Fact]
    public async Task CreateWarehouse_IsPersistedAndUsableAsStockLocation()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var warehouses = scope.ServiceProvider.GetRequiredService<IRepository<Warehouse>>();

        var code = Unique("WH");
        var result = await sender.Send(new CreateWarehouseCommand(code, "مخزن فرع", "عنوان المخزن"));

        Assert.True(result.IsSuccess, result.Error);
        var stored = await warehouses.Query().AsNoTracking().FirstAsync(w => w.Id == result.Value);
        Assert.Equal(code, stored.Code);
        Assert.Equal("مخزن فرع", stored.Name);
    }

    [Fact]
    public async Task CreateWarehouse_DuplicateCode_IsRejected()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var code = Unique("WHDUP");
        Assert.True((await sender.Send(new CreateWarehouseCommand(code, "أول", null))).IsSuccess);

        var second = await sender.Send(new CreateWarehouseCommand(code, "ثانٍ", null));
        Assert.False(second.IsSuccess);
        Assert.Contains(code, second.Error!);
    }

    // ── أنواع المصاريف ──

    [Fact]
    public async Task CreateExpenseType_DuplicateName_IsRejected_AndFirstIsPersisted()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var types = scope.ServiceProvider.GetRequiredService<IRepository<ExpenseType>>();

        var name = Unique("مصروف");
        var first = await sender.Send(new CreateExpenseTypeCommand(name));
        Assert.True(first.IsSuccess, first.Error);
        Assert.True(await types.Query().AnyAsync(e => e.Id == first.Value));

        var second = await sender.Send(new CreateExpenseTypeCommand(name));
        Assert.False(second.IsSuccess);
        Assert.Contains(name, second.Error!);
    }

    // ── المناطق ──

    [Fact]
    public async Task CreateArea_PersistsCodeNameAndDescription()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var areas = scope.ServiceProvider.GetRequiredService<IRepository<Area>>();

        var code = Unique("AR");
        var result = await sender.Send(new CreateAreaCommand(code, "منطقة تجريبية", "وصف المنطقة"));

        Assert.True(result.IsSuccess, result.Error);
        var stored = await areas.Query().AsNoTracking().FirstAsync(a => a.Id == result.Value);
        Assert.Equal(code, stored.Code);
        Assert.Equal("منطقة تجريبية", stored.Name);
        Assert.Equal("وصف المنطقة", stored.Description);
    }

    [Fact]
    public async Task CreateArea_DuplicateCode_IsRejected()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var code = Unique("ARDUP");
        Assert.True((await sender.Send(new CreateAreaCommand(code, "أول", null))).IsSuccess);

        var second = await sender.Send(new CreateAreaCommand(code, "ثانٍ", null));
        Assert.False(second.IsSuccess);
        Assert.Contains(code, second.Error!);
    }

    [Fact]
    public async Task SeededBaseData_IncludesMainWarehouseAndPieceUnit()
    {
        using var scope = fixture.CreateScope();
        var warehouses = scope.ServiceProvider.GetRequiredService<IRepository<Warehouse>>();
        var units = scope.ServiceProvider.GetRequiredService<IRepository<UnitOfMeasure>>();

        Assert.True(await warehouses.Query().AnyAsync(w => w.Code == "MAIN"));
        Assert.True(await units.Query().AnyAsync(u => u.Name == "قطعة"));
    }
}
