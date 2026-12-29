using CleverSys.Domain.Common;
using CleverSys.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleverSys.Infrastructure.Persistence.Configurations;

public sealed class CompanyProfileConfiguration : IEntityTypeConfiguration<CompanyProfile>
{
    public void Configure(EntityTypeBuilder<CompanyProfile> builder)
    {
        builder.ToTable("CompanyProfiles");

        builder.Property(p => p.PrimaryLanguage).HasMaxLength(10).IsRequired();
        builder.PrimitiveCollection(p => p.EnabledLanguages).IsRequired();
        builder.Property(p => p.TaxRegistrationNumber).HasMaxLength(20).IsRequired();
        builder.Property(p => p.CommercialRegistrationNo).HasMaxLength(30);
        builder.Property(p => p.EInvoiceInternalCode).HasMaxLength(36);

        builder.ComplexProperty(p => p.StandardLogo, logo =>
        {
            logo.IsRequired();
            logo.Property(l => l.Content);
            logo.Property(l => l.ContentType).HasMaxLength(50).IsRequired();
            logo.Property(l => l.FileName).HasMaxLength(200).IsRequired();
            logo.Property(l => l.Width);
            logo.Property(l => l.Height);
            logo.Property(l => l.HasAlpha);
        });

        builder.ComplexProperty(p => p.ThermalLogo, logo =>
        {
            logo.IsRequired();
            logo.Property(l => l.Content);
            logo.Property(l => l.ContentType).HasMaxLength(50).IsRequired();
            logo.Property(l => l.FileName).HasMaxLength(200).IsRequired();
            logo.Property(l => l.Width);
            logo.Property(l => l.Height);
            logo.Property(l => l.HasAlpha);
        });

        builder.OwnsOne(p => p.PrintDefaults, pd =>
        {
            pd.Property(x => x.DefaultPrintTrigger).HasColumnName("DefaultPrintTrigger");
            pd.Property(x => x.DefaultTemplateType).HasColumnName("DefaultTemplateType");
            pd.Property(x => x.DefaultCopies).HasColumnName("DefaultCopies");
        });

        builder.OwnsOne(p => p.Address, address =>
        {
            address.Property(x => x.Line1).HasColumnName("AddressLine1").HasMaxLength(200);
            address.Property(x => x.Line2).HasColumnName("AddressLine2").HasMaxLength(200);
            address.Property(x => x.City).HasColumnName("AddressCity").HasMaxLength(150).IsRequired();
            address.Property(x => x.Governorate).HasColumnName("Governorate").HasMaxLength(100);
            address.Property(x => x.PostalCode).HasColumnName("PostalCode").HasMaxLength(20);
            address.Property(x => x.Country).HasColumnName("Country").HasMaxLength(100).IsRequired();
        });

        builder.OwnsOne(p => p.Contact, contact =>
        {
            contact.Property(x => x.Address).HasColumnName("Address").HasMaxLength(300);
            contact.Property(x => x.City).HasColumnName("City").HasMaxLength(150);
            contact.Property(x => x.Phone).HasColumnName("Phone").HasMaxLength(50);
            contact.Property(x => x.Mobile).HasColumnName("Mobile").HasMaxLength(50);
        });

        builder.OwnsMany(p => p.Names, owned =>
        {
            owned.Property(x => x.Language).HasColumnName("Language").HasMaxLength(10).IsRequired();
            owned.Property(x => x.Text).HasColumnName("Text").HasMaxLength(300).IsRequired();
            owned.ToTable("CompanyProfiles_Names");
        });

        builder.OwnsMany(p => p.LegalFooters, owned =>
        {
            owned.Property(x => x.Language).HasColumnName("Language").HasMaxLength(10).IsRequired();
            owned.Property(x => x.Text).HasColumnName("Text").HasMaxLength(500).IsRequired();
            owned.ToTable("CompanyProfiles_LegalFooters");
        });

        builder.OwnsMany(p => p.ReturnPolicies, owned =>
        {
            owned.Property(x => x.Language).HasColumnName("Language").HasMaxLength(10).IsRequired();
            owned.Property(x => x.Text).HasColumnName("Text").HasMaxLength(500).IsRequired();
            owned.ToTable("CompanyProfiles_ReturnPolicies");
        });
    }
}

public sealed class BranchConfiguration : IEntityTypeConfiguration<Branch>
{
    public void Configure(EntityTypeBuilder<Branch> builder)
    {
        builder.ToTable("Branches");

        builder.Property(b => b.Code).HasMaxLength(Branch.CodeMaxLength).IsRequired();
        builder.Property(b => b.Name).HasMaxLength(200).IsRequired();
        builder.Property(b => b.TaxRegistrationNumber).HasMaxLength(20);
        builder.Property(b => b.CommercialRegistrationNo).HasMaxLength(30);

        builder.HasOne<CompanyProfile>()
            .WithMany()
            .HasForeignKey(b => b.CompanyProfileId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(b => new { b.CompanyProfileId, b.Code }).IsUnique();

        builder.OwnsOne(b => b.Address, address =>
        {
            address.Property(x => x.Line1).HasColumnName("AddressLine1").HasMaxLength(200);
            address.Property(x => x.Line2).HasColumnName("AddressLine2").HasMaxLength(200);
            address.Property(x => x.City).HasColumnName("AddressCity").HasMaxLength(150).IsRequired();
            address.Property(x => x.Governorate).HasColumnName("Governorate").HasMaxLength(100);
            address.Property(x => x.PostalCode).HasColumnName("PostalCode").HasMaxLength(20);
            address.Property(x => x.Country).HasColumnName("Country").HasMaxLength(100).IsRequired();
        });

        builder.OwnsOne(b => b.Contact, contact =>
        {
            contact.Property(x => x.Address).HasColumnName("Address").HasMaxLength(300);
            contact.Property(x => x.City).HasColumnName("City").HasMaxLength(150);
            contact.Property(x => x.Phone).HasColumnName("Phone").HasMaxLength(50);
            contact.Property(x => x.Mobile).HasColumnName("Mobile").HasMaxLength(50);
        });

        builder.OwnsMany(b => b.HeaderOverrides, owned =>
        {
            owned.Property(x => x.Language).HasColumnName("Language").HasMaxLength(10).IsRequired();
            owned.Property(x => x.Text).HasColumnName("Text").HasMaxLength(500).IsRequired();
            owned.ToTable("Branches_HeaderOverrides");
        });

        builder.OwnsMany(b => b.FooterOverrides, owned =>
        {
            owned.Property(x => x.Language).HasColumnName("Language").HasMaxLength(10).IsRequired();
            owned.Property(x => x.Text).HasColumnName("Text").HasMaxLength(500).IsRequired();
            owned.ToTable("Branches_FooterOverrides");
        });
    }
}

public sealed class ReceiptTemplateConfiguration : IEntityTypeConfiguration<ReceiptTemplate>
{
    public void Configure(EntityTypeBuilder<ReceiptTemplate> builder)
    {
        builder.ToTable("ReceiptTemplates");

        builder.Property(r => r.Name).HasMaxLength(150).IsRequired();
        builder.HasIndex(r => new { r.TemplateType, r.IsActive });
    }
}

public sealed class PrintJobConfiguration : IEntityTypeConfiguration<PrintJob>
{
    public void Configure(EntityTypeBuilder<PrintJob> builder)
    {
        builder.ToTable("PrintJobs");

        builder.Property(j => j.DocumentNumber).HasMaxLength(PrintJob.DocumentNumberMaxLength).IsRequired();
        builder.Property(j => j.PrinterName).HasMaxLength(PrintJob.PrinterNameMaxLength);
        builder.Property(j => j.LastError).HasMaxLength(PrintJob.LastErrorMaxLength);
        builder.Property(j => j.BarcodeValue).HasMaxLength(128);
        // نفس طول العمود في هجرة AddPrintJobPreferredLot — من غيرها الموديل بيقول nvarchar(max)
        // وأول هجرة جديدة كانت هتحاول تغيّر نوع العمود.
        builder.Property(j => j.PreferredLotNumber).HasMaxLength(50);

        builder.HasIndex(j => new { j.DocumentType, j.DocumentId });
        builder.HasIndex(j => new { j.Status, j.DocumentType });
    }
}