using CleverSys.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleverSys.Infrastructure.Persistence.Configurations;

public sealed class MobileSessionConfiguration : IEntityTypeConfiguration<MobileSession>
{
    public void Configure(EntityTypeBuilder<MobileSession> builder)
    {
        builder.ToTable("MobileSessions");

        builder.Property(s => s.DeviceId).HasMaxLength(MobileSession.DeviceIdMaxLength).IsRequired();
        builder.Property(s => s.DeviceName).HasMaxLength(MobileSession.DeviceNameMaxLength).IsRequired();
        builder.Property(s => s.Platform).HasMaxLength(MobileSession.PlatformMaxLength);
        builder.Property(s => s.RevokedBy).HasMaxLength(100);

        // القايمة بتتعرض لكل مستخدم، والفحص في كل طلب بيدوّر على الجلسة بالمعرّف.
        builder.HasIndex(s => s.UserId);
        builder.HasIndex(s => new { s.UserId, s.DeviceId });
    }
}
