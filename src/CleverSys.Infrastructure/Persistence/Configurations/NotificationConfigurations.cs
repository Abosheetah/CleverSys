using CleverSys.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleverSys.Infrastructure.Persistence.Configurations;

public sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("Notifications");
        builder.Property(n => n.Message).HasMaxLength(1000);
        builder.HasIndex(n => new { n.Kind, n.IsRead });

        builder.HasOne(n => n.Customer)
            .WithMany()
            .HasForeignKey(n => n.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(n => n.SalesInvoice)
            .WithMany()
            .HasForeignKey(n => n.SalesInvoiceId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(n => n.InstallmentPlan)
            .WithMany()
            .HasForeignKey(n => n.InstallmentPlanId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class NotificationSettingConfiguration : IEntityTypeConfiguration<NotificationSetting>
{
    public void Configure(EntityTypeBuilder<NotificationSetting> builder)
    {
        builder.ToTable("NotificationSettings");
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.HasKey(s => s.Id);
        builder.Property(s => s.AdminWhatsAppNumber).HasMaxLength(30);
        builder.Property(s => s.WhatsAppMessageTemplate).HasMaxLength(1000);
        builder.Property(s => s.WhatsAppInstanceId).HasMaxLength(100);
        builder.Property(s => s.WhatsAppApiToken).HasMaxLength(400);
        builder.Property(s => s.WhatsAppCountryCode).HasMaxLength(5);
    }
}