using CleverSys.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleverSys.Infrastructure.Persistence.Configurations;

public sealed class DigitalScaleSettingConfiguration : IEntityTypeConfiguration<DigitalScaleSetting>
{
    public void Configure(EntityTypeBuilder<DigitalScaleSetting> builder)
    {
        builder.ToTable("DigitalScaleSettings");
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.HasKey(s => s.Id);
        builder.Property(s => s.ScalePortName).HasMaxLength(50);
        builder.Property(s => s.LabelPrinterPort).HasMaxLength(100);
        builder.Property(s => s.BarcodePrefix).HasMaxLength(2).IsRequired();
    }
}
