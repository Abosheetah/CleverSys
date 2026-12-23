using CleverSys.Application.Features.Items;
using CleverSys.Application.Services.Barcode;
using CleverSys.Domain.Common;
using CleverSys.Domain.Entities;
using CleverSys.Infrastructure.Persistence;
using CleverSys.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.CostFlow.Tests;

/// <summary>
/// توليد الباركود للصنف: لازم يرجّع باركود داخلي صالح، ويبعد عن أي باركود مسجّل
/// (حتى لصنف محذوف، لأن الفهرس الفريد على العمود عام)، ويبعد عن بادئة الميزان.
/// </summary>
public sealed class GenerateItemBarcodeTests
{
    private static AppDbContext NewContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"item-barcode-{Guid.NewGuid():N}")
            .Options);

    /// <summary>مولّد بيرجّع أرقام محددة بالترتيب — عشان اختبار التصادم يبقى حتمي.</summary>
    private sealed class ScriptedGenerator(params string[] codes) : IInternalBarcodeNumberGenerator
    {
        private int _index;

        public int Calls { get; private set; }

        public string? LastAvoidPrefix { get; private set; }

        public string Next(string? avoidTwoDigitPrefix = null)
        {
            Calls++;
            LastAvoidPrefix = avoidTwoDigitPrefix;
            return codes[Math.Min(_index++, codes.Length - 1)];
        }
    }

    private static GenerateItemBarcodeQueryHandler NewHandler(
        AppDbContext context,
        IInternalBarcodeNumberGenerator generator) =>
        new(new Repository<ItemBarcode>(context), new Repository<DigitalScaleSetting>(context), generator);

    [Fact]
    public async Task ReturnsAFreeInternalBarcode()
    {
        using var context = NewContext();
        var code = InternalBarcode.Generate(new Random(1));

        var result = await NewHandler(context, new ScriptedGenerator(code))
            .Handle(new GenerateItemBarcodeQuery(), default);

        Assert.True(result.IsSuccess);
        Assert.Equal(code, result.Value);
        Assert.True(InternalBarcode.IsInternalUse(result.Value));
    }

    [Fact]
    public async Task SkipsABarcodeAlreadySavedForAnotherItem()
    {
        using var context = NewContext();
        var taken = InternalBarcode.Generate(new Random(2));
        var free = InternalBarcode.Generate(new Random(3));

        var item = Item.Create("SKU-1", "صنف موجود");
        item.AddBarcode(taken, isPrimary: true);
        context.Items.Add(item);
        await context.SaveChangesAsync();

        var generator = new ScriptedGenerator(taken, free);
        var result = await NewHandler(context, generator).Handle(new GenerateItemBarcodeQuery(), default);

        Assert.True(result.IsSuccess);
        Assert.Equal(free, result.Value);
        Assert.Equal(2, generator.Calls);
    }

    [Fact]
    public async Task SkipsABarcodeTypedInTheSameForm()
    {
        using var context = NewContext();
        var typed = InternalBarcode.Generate(new Random(11));
        var free = InternalBarcode.Generate(new Random(12));

        var result = await NewHandler(context, new ScriptedGenerator(typed, free))
            .Handle(new GenerateItemBarcodeQuery([typed]), default);

        Assert.True(result.IsSuccess);
        Assert.Equal(free, result.Value);
    }

    [Fact]
    public async Task GivesUpAfterTwentyCollisions()
    {
        using var context = NewContext();
        var taken = InternalBarcode.Generate(new Random(21));

        var item = Item.Create("SKU-2", "صنف موجود");
        item.AddBarcode(taken, isPrimary: true);
        context.Items.Add(item);
        await context.SaveChangesAsync();

        var generator = new ScriptedGenerator(taken);
        var result = await NewHandler(context, generator).Handle(new GenerateItemBarcodeQuery(), default);

        Assert.False(result.IsSuccess);
        Assert.Contains("تعذّر توليد باركود فريد", result.Error);
        Assert.Equal(20, generator.Calls);
    }

    [Fact]
    public async Task AvoidsTheDigitalScalePrefix()
    {
        using var context = NewContext();
        context.DigitalScaleSettings.Add(DigitalScaleSetting.Create(barcodePrefix: "24"));
        await context.SaveChangesAsync();

        var generator = new ScriptedGenerator(InternalBarcode.Generate(new Random(31)));
        await NewHandler(context, generator).Handle(new GenerateItemBarcodeQuery(), default);

        Assert.Equal("24", generator.LastAvoidPrefix);
    }
}
