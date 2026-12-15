using CleverSys.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleverSys.Infrastructure.Persistence.Configurations;

/// <summary>
/// تهيئة صنف الميزان الرقمي: كود الوزن (5 أرقام) المستخدم في باركود الليبل،
/// بفهرس فريد مُرشّح يمنع تكراره بين الأصناف مع السماح بأن يكون فارغاً.
/// </summary>
public sealed class ItemConfiguration : IEntityTypeConfiguration<Item>
{
    public void Configure(EntityTypeBuilder<Item> builder)
    {
        builder.ToTable("Items");

        builder.Property(i => i.AverageCost).HasPrecision(18, 4);
        builder.Property(i => i.LastPurchaseCost).HasPrecision(18, 4);

        builder.Property(i => i.WeightCode).HasMaxLength(5);

        builder.HasIndex(i => i.WeightCode)
            .IsUnique()
            .HasFilter("[WeightCode] IS NOT NULL");
    }
}

/// <summary>
/// تهيئة جدول باركودات الأصناف (ProductBarcodes) — علاقة واحد-إلى-متعدد مع <see cref="Item"/>.
/// الفهرسة مصمّمة لبحث الباركود بزمن أقل من ميلي ثانية حتى مع ملايين السجلات.
/// </summary>
public sealed class ItemBarcodeConfiguration : IEntityTypeConfiguration<ItemBarcode>
{
    public void Configure(EntityTypeBuilder<ItemBarcode> builder)
    {
        builder.ToTable("ItemBarcodes");

        builder.Property(x => x.Barcode).HasMaxLength(128).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(300);

        // فهرس فريد عالمي: يمنع تكرار الباركود بين الأصناف المختلفة، ويجعل
        // استعلام الماسح الضوئي (seek على عمود فريد) بزمن تحت الميلي ثانية.
        builder.HasIndex(x => x.Barcode).IsUnique();

        // فهرس المفتاح الأجنبي — يبقي تحميل باركودات صنفٍ ما سريعاً.
        builder.HasIndex(x => x.ItemId);

        // فهرس فريد مُرشّح: يضمن ألّا يكون للصنف الواحد أكثر من باركود أساسي واحد.
        builder.HasIndex(x => new { x.ItemId, x.IsPrimary })
            .IsUnique()
            .HasFilter("[IsPrimary] = 1");

        builder.HasOne(x => x.Item)
            .WithMany(i => i.Barcodes)
            .HasForeignKey(x => x.ItemId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.ItemUnit)
            .WithMany()
            .HasForeignKey(x => x.ItemUnitId);
    }
}
