using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleverSys.Infrastructure.Persistence.Configurations;

public sealed class StockTransferConfiguration : IEntityTypeConfiguration<StockTransfer>
{
    public void Configure(EntityTypeBuilder<StockTransfer> builder)
    {
        builder.ToTable("StockTransfers", table =>
        {
            table.HasCheckConstraint("CK_StockTransfers_Status", "[Status] BETWEEN 0 AND 3");
            table.HasCheckConstraint("CK_StockTransfers_Warehouses", "[FromWarehouseId] <> [ToWarehouseId]");
        });
        builder.Property(x => x.Number).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(1000);
        builder.Property(x => x.Status)
            .HasConversion<int>()
            .HasDefaultValue(StockTransferStatus.Draft);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => x.Number).IsUnique();

        builder.HasOne(x => x.FromWarehouse)
            .WithMany()
            .HasForeignKey(x => x.FromWarehouseId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.ToWarehouse)
            .WithMany()
            .HasForeignKey(x => x.ToWarehouseId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.Items)
            .WithOne(i => i.StockTransfer)
            .HasForeignKey(i => i.StockTransferId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class StockTransferLineConfiguration : IEntityTypeConfiguration<StockTransferLine>
{
    public void Configure(EntityTypeBuilder<StockTransferLine> builder)
    {
        builder.ToTable("StockTransferLines", table =>
        {
            table.HasCheckConstraint("CK_StockTransferLines_Quantity", "[Quantity] > 0");
            // الاستلام الجزئي: الكمية المستلمة بين صفر والكمية المرسلة — مفيش استلام بالسالب ولا أكتر من الشحنة.
            table.HasCheckConstraint("CK_StockTransferLines_Received", "[ReceivedQuantity] >= 0 AND [ReceivedQuantity] <= [Quantity]");
        });
        builder.Property(x => x.Quantity).HasPrecision(19, 4);
        builder.Property(x => x.ReceivedQuantity).HasPrecision(19, 4);
        builder.HasIndex(x => new { x.StockTransferId, x.ItemId }).IsUnique();

        builder.HasOne(x => x.StockTransfer)
            .WithMany(t => t.Items)
            .HasForeignKey(x => x.StockTransferId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Item)
            .WithMany()
            .HasForeignKey(x => x.ItemId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}