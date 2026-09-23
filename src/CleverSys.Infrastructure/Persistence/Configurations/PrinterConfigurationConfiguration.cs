using CleverSys.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleverSys.Infrastructure.Persistence.Configurations;

public sealed class PrinterConfigurationConfiguration : IEntityTypeConfiguration<PrinterConfiguration>
{
    public void Configure(EntityTypeBuilder<PrinterConfiguration> builder)
    {
        builder.ToTable("PrinterConfigurations");
        builder.Property(p => p.Name).HasMaxLength(100).IsRequired();
        builder.Property(p => p.ConnectionType).HasMaxLength(20).IsRequired(); // "ZPL", "EPL", "HTTP", "USB"
        builder.Property(p => p.PortOrAddress).IsRequired();
        builder.Property(p => p.Dpi).HasDefaultValue(203);
        builder.Property(p => p.LabelWidth).HasDefaultValue(104); // mm (default 4 inch)
        builder.Property(p => p.LabelHeight).HasDefaultValue(38); // mm (default 1.5 inch)
        builder.Property(p => p.LeftMargin).HasDefaultValue(5); // mm
        builder.Property(p => p.TopMargin).HasDefaultValue(5); // mm
        builder.Property(p => p.RightMargin).HasDefaultValue(5); // mm
        builder.Property(p => p.BottomMargin).HasDefaultValue(5); // mm
        builder.Property(p => p.GapSensor).HasDefaultValue(0); // mm, 0 = continuous
        builder.Property(p => p.FeedSpeed).HasDefaultValue(50); // mm/s
        builder.Property(p => p.BurnRate).HasDefaultValue(80);
        builder.Property(p => p.IsActive).HasDefaultValue(true);
        builder.HasKey(p => p.Id);
    }
}