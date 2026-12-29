using CleverSys.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleverSys.Infrastructure.Persistence.Configurations;

/// <summary>
/// تهيئة سجل تغييرات أسعار البيع: سطر لكل تعديل بسعر الصنف القديم والجديد،
/// مفهرس على (الصنف، وقت التغيير) عشان سجل الصنف يطلع بسرعة.
/// </summary>
public sealed class ItemPriceChangeLogConfiguration : IEntityTypeConfiguration<ItemPriceChangeLog>
{
    public void Configure(EntityTypeBuilder<ItemPriceChangeLog> builder)
    {
        builder.ToTable("ItemPriceChangeLogs");

        builder.Property(x => x.OldPrice).HasPrecision(19, 4);
        builder.Property(x => x.NewPrice).HasPrecision(19, 4);
        builder.Property(x => x.ChangedByUsername).HasMaxLength(100);
        builder.Property(x => x.Reason).HasMaxLength(300);

        builder.HasOne(x => x.Item)
            .WithMany()
            .HasForeignKey(x => x.ItemId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.ItemId, x.ChangedAt });
    }
}
