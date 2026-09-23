using CleverSys.Domain.Common;
using CleverSys.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleverSys.Infrastructure.Persistence.Configurations;

public sealed class PartyConfiguration : IEntityTypeConfiguration<Party>
{
    public void Configure(EntityTypeBuilder<Party> builder)
    {
        builder.ToTable("Parties");
        builder.HasDiscriminator<string>("PartyType")
            .HasValue<Customer>(nameof(Customer))
            .HasValue<Supplier>(nameof(Supplier));

        builder.Property(p => p.Code).HasMaxLength(100).IsRequired();
        builder.Property(p => p.CompanyName).HasMaxLength(300).IsRequired();
        builder.Property(p => p.Name).HasMaxLength(300).IsRequired();
        builder.Property(p => p.CardNumber).HasMaxLength(50);

        builder.HasIndex("PartyType", "Code")
            .HasDatabaseName("IX_Parties_PartyType_Code")
            .IsUnique();

        builder.HasOne(p => p.Currency)
            .WithMany()
            .HasForeignKey(p => p.CurrencyId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(p => p.Area)
            .WithMany()
            .HasForeignKey(p => p.AreaId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.OwnsOne(p => p.Contact, contact =>
        {
            contact.Property(c => c.Address).HasColumnName("Address").HasMaxLength(300);
            contact.Property(c => c.City).HasColumnName("City").HasMaxLength(150);
            contact.Property(c => c.Phone).HasColumnName("Phone").HasMaxLength(50);
            contact.Property(c => c.Mobile).HasColumnName("Mobile").HasMaxLength(50);
        });
    }
}