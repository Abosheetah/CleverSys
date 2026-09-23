using CleverSys.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleverSys.Infrastructure.Persistence.Configurations;

public sealed class ItemWarehouseStockConfiguration : IEntityTypeConfiguration<ItemWarehouseStock>
{
    public void Configure(EntityTypeBuilder<ItemWarehouseStock> builder)
    {
        builder.ToTable("ItemWarehouseStocks");
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => new { x.ItemId, x.WarehouseId }).IsUnique();
        builder.HasOne(x => x.Item)
            .WithMany(i => i.Stocks)
            .HasForeignKey(x => x.ItemId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Warehouse)
            .WithMany(w => w.Stocks)
            .HasForeignKey(x => x.WarehouseId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class InventoryAdjustmentConfiguration : IEntityTypeConfiguration<InventoryAdjustment>
{
    public void Configure(EntityTypeBuilder<InventoryAdjustment> builder)
    {
        builder.ToTable("InventoryAdjustments");
        builder.Property(x => x.Number).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(1000);
        builder.HasIndex(x => x.Number).IsUnique();

        builder.HasOne(x => x.Warehouse)
            .WithMany()
            .HasForeignKey(x => x.WarehouseId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.JournalEntry)
            .WithMany()
            .HasForeignKey(x => x.JournalEntryId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.Items)
            .WithOne(i => i.Adjustment)
            .HasForeignKey(i => i.AdjustmentId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class InventoryAdjustmentItemConfiguration : IEntityTypeConfiguration<InventoryAdjustmentItem>
{
    public void Configure(EntityTypeBuilder<InventoryAdjustmentItem> builder)
    {
        builder.ToTable("InventoryAdjustmentItems");

        builder.HasOne(x => x.Adjustment)
            .WithMany(a => a.Items)
            .HasForeignKey(x => x.AdjustmentId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Item)
            .WithMany()
            .HasForeignKey(x => x.ItemId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}