using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Printing;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.IntegrationTests.FinancialIntegrity;

/// <summary>
/// محتوى الملصق من المخزون: الصلاحية المطبوعة هي أقرب صلاحية (FEFO)،
/// ولو المستخدم اختار دفعة معيّنة تُحترم، والملصق بياخد اسم الصنف وسعر بيعه.
/// </summary>
[Collection("db")]
public sealed class LabelContentIntegrationTests(TestFixture fixture)
{
    [Fact]
    public async Task LabelContent_UsesNearestExpiryByDefault_AndHonoursTheChosenLot()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var fifo = scope.ServiceProvider.GetRequiredService<IFifoCostService>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var parties = await FinancialTestKit.CreatePartiesAsync(scope, FinancialTestKit.Tag("LBL"));

        // دفعتان لنفس الصنف: القريبة انتهاءً هي اللي المفروض تُطبع افتراضياً.
        fifo.AddLayer(parties.ItemId, parties.WarehouseId, 5m, 60m, DateTime.Today.AddDays(-10),
            "TestLot", lotNumber: "LOT-FAR", expiryDate: new DateOnly(2027, 6, 30));

        fifo.AddLayer(parties.ItemId, parties.WarehouseId, 3m, 62m, DateTime.Today.AddDays(-2),
            "TestLot", lotNumber: "LOT-NEAR", expiryDate: new DateOnly(2027, 1, 31));

        await unitOfWork.SaveChangesAsync();

        var byDefault = await sender.Send(new GetLabelContentQuery(parties.ItemId, "Item"));
        Assert.True(byDefault.IsSuccess, byDefault.Error);
        Assert.Equal("LOT-NEAR", byDefault.Value!.LotNumber);
        Assert.Equal(new DateOnly(2027, 1, 31), byDefault.Value.ExpiryDate);
        Assert.False(string.IsNullOrWhiteSpace(byDefault.Value.Name));
        Assert.NotNull(byDefault.Value.Price);
        Assert.Contains(byDefault.Value.AvailableLots, lot => lot.LotNumber == "LOT-NEAR");
        Assert.Contains(byDefault.Value.AvailableLots, lot => lot.LotNumber == "LOT-FAR");

        var chosen = await sender.Send(new GetLabelContentQuery(parties.ItemId, "Item", "LOT-FAR"));
        Assert.True(chosen.IsSuccess, chosen.Error);
        Assert.Equal("LOT-FAR", chosen.Value!.LotNumber);
        Assert.Equal(new DateOnly(2027, 6, 30), chosen.Value.ExpiryDate);

        var unknownLot = await sender.Send(new GetLabelContentQuery(parties.ItemId, "Item", "LOT-DOES-NOT-EXIST"));
        Assert.True(unknownLot.IsSuccess, unknownLot.Error);
        Assert.Equal("LOT-NEAR", unknownLot.Value!.LotNumber);
    }

    [Fact]
    public async Task LabelJob_KeepsTheChosenLotSoTheWorkerPrintsTheRightExpiry()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var parties = await FinancialTestKit.CreatePartiesAsync(scope, FinancialTestKit.Tag("LBLJ"));

        var templates = await sender.Send(new CleverSys.Application.Features.Printing.GetLabelTemplatesQuery(IncludeInactive: false));
        Assert.True(templates.IsSuccess, templates.Error);
        Assert.NotEmpty(templates.Value!);

        var job = await sender.Send(new EnqueueBarcodePrintCommand(
            parties.ItemId,
            "Item",
            "1234567",
            templates.Value!.First().Id,
            PrinterConfigurationId: null,
            Copies: 1,
            PreferredLotNumber: "LOT-CHOSEN"));

        Assert.True(job.IsSuccess, job.Error);
        Assert.Equal("LOT-CHOSEN", job.Value!.PreferredLotNumber);
    }
}
