using CleverSys.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleverSys.Infrastructure.Persistence.Configurations;

public sealed class LabelTemplateConfiguration : IEntityTypeConfiguration<LabelTemplate>
{
    public void Configure(EntityTypeBuilder<LabelTemplate> builder)
    {
        builder.ToTable("LabelTemplates");
        builder.Property(t => t.Name).HasMaxLength(LabelTemplate.NameMaxLength).IsRequired();
        builder.Property(t => t.Description).HasMaxLength(200);
        builder.Property(t => t.TemplateType).IsRequired();
        builder.Property(t => t.EnabledDocumentTypes).IsRequired();
        builder.Property(t => t.Copies).HasDefaultValue(1);
        builder.Property(t => t.IncludePrice).HasDefaultValue(false);
        builder.Property(t => t.IncludeExpiryDate).HasDefaultValue(false);
        builder.Property(t => t.IncludeWarehouse).HasDefaultValue(false);
        builder.Property(t => t.IncludeLocation).HasDefaultValue(false);
        builder.Property(t => t.FieldOrder).HasMaxLength(100).HasDefaultValue("barcode,name,price,expiry,warehouse,location");
        builder.Property(t => t.TextFont).HasMaxLength(50).HasDefaultValue("Arial");
        builder.Property(t => t.TextFontSize).HasDefaultValue(10);
        builder.Property(t => t.TextBold).HasDefaultValue(false);
        builder.Property(t => t.BarcodeHeight).HasDefaultValue(50);
        builder.Property(t => t.BarcodeWidth).HasDefaultValue(2);
        builder.Property(t => t.BarcodeType).IsRequired();
        builder.Property(t => t.IsActive).HasDefaultValue(true);
        builder.HasKey(t => t.Id);
        builder.HasIndex(t => new { t.TemplateType, t.IsActive });
    }
}