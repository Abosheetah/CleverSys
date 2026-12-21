using CleverSys.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleverSys.Infrastructure.Persistence.Configurations;

public sealed class LicenseConfiguration : IEntityTypeConfiguration<License>
{
    public void Configure(EntityTypeBuilder<License> builder)
    {
        builder.ToTable("Licenses");
        builder.Property(l => l.Id).ValueGeneratedNever();
        builder.HasKey(l => l.Id);
        builder.Property(l => l.RequestCode).HasMaxLength(License.RequestCodeMaxLength).IsRequired();
        builder.HasIndex(l => l.RequestCode).IsUnique();
        builder.Property(l => l.LicenseType).HasMaxLength(20).IsRequired();
        builder.Property(l => l.CompanyName).HasMaxLength(License.CompanyNameMaxLength);
        builder.Property(l => l.LicenseSerial).HasMaxLength(License.LicenseSerialMaxLength);
        builder.Property(l => l.ActivationCode).HasMaxLength(License.ActivationCodeMaxLength);

        // حقول التجربة: كود الجهاز، مدتها، بدايتها، آخر وقت شوهد فيه البرنامج، وعدد مرات رجوع الساعة.
        builder.Property(l => l.DeviceId).HasMaxLength(License.DeviceIdMaxLength);
        builder.Property(l => l.TrialDays).HasDefaultValue(0);
        builder.Property(l => l.ClockRollbackCount).HasDefaultValue(0);
    }
}