using CleverSys.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleverSys.Infrastructure.Persistence.Configurations;

public sealed class InventoryCostLayerConfiguration : IEntityTypeConfiguration<InventoryCostLayer>
{
    public void Configure(EntityTypeBuilder<InventoryCostLayer> builder)
    {
        builder.ToTable("InventoryCostLayers");

        builder.Property(x => x.UnitCost).HasPrecision(19, 4);
        builder.Property(x => x.OriginalQuantity).HasPrecision(19, 4);
        builder.Property(x => x.RemainingQuantity).HasPrecision(19, 4);
        builder.Property(x => x.SourceType).HasMaxLength(40).IsRequired();
        builder.Property(x => x.Reference).HasMaxLength(60);
        builder.Property(x => x.LotNumber).HasMaxLength(60);

        // الاستهلاك بيبدأ من أقدم طبقة ليها رصيد، فالترتيب ده هو مسار القراءة الساخن.
        builder.HasIndex(x => new { x.ItemId, x.WarehouseId, x.ReceivedAt });

        // الطبقات اللي ليها صلاحية بتتصرف بالأقرب انتهاءً (FEFO).
        builder.HasIndex(x => new { x.ItemId, x.WarehouseId, x.ExpiryDate });

        builder.HasOne(x => x.Item)
            .WithMany()
            .HasForeignKey(x => x.ItemId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Warehouse)
            .WithMany()
            .HasForeignKey(x => x.WarehouseId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class InventoryCostConsumptionConfiguration : IEntityTypeConfiguration<InventoryCostConsumption>
{
    public void Configure(EntityTypeBuilder<InventoryCostConsumption> builder)
    {
        builder.ToTable("InventoryCostConsumptions");

        builder.Property(x => x.Quantity).HasPrecision(19, 4);
        builder.Property(x => x.UnitCost).HasPrecision(19, 4);
        builder.Property(x => x.SourceType).HasMaxLength(40).IsRequired();

        builder.HasIndex(x => new { x.ItemId, x.WarehouseId, x.ConsumedAt });
        builder.HasIndex(x => x.SourceLineId);

        builder.HasOne(x => x.Layer)
            .WithMany()
            .HasForeignKey(x => x.LayerId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

