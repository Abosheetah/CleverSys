using CleverSys.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleverSys.Infrastructure.Persistence.Configurations;

public sealed class BackupSettingConfiguration : IEntityTypeConfiguration<BackupSetting>
{
    public void Configure(EntityTypeBuilder<BackupSetting> builder)
    {
        builder.ToTable("BackupSettings");

        builder.Property(setting => setting.FolderPath).HasMaxLength(400);
        builder.Property(setting => setting.RetentionCount).HasDefaultValue(BackupSetting.DefaultRetentionCount);
        builder.Property(setting => setting.DailyEnabled).HasDefaultValue(true);
    }
}
