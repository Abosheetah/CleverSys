using CleverSys.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleverSys.Infrastructure.Persistence.Configurations;

public sealed class SalesInvoiceConfiguration : IEntityTypeConfiguration<SalesInvoice>
{
    public void Configure(EntityTypeBuilder<SalesInvoice> builder)
    {
        builder.ToTable("SalesInvoices");
        builder.Property(s => s.Number).HasMaxLength(50).IsRequired();
        builder.Property(s => s.Notes).HasMaxLength(1000);
        builder.HasIndex(s => s.Number).IsUnique();

        builder.HasOne(s => s.Customer).WithMany().HasForeignKey(s => s.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(s => s.Warehouse).WithMany().HasForeignKey(s => s.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(s => s.CashierShift).WithMany().HasForeignKey(s => s.CashierShiftId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(s => s.Items).WithOne(i => i.Invoice).HasForeignKey(i => i.InvoiceId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class SalesInvoiceItemConfiguration : IEntityTypeConfiguration<SalesInvoiceItem>
{
    public void Configure(EntityTypeBuilder<SalesInvoiceItem> builder)
    {
        builder.ToTable("SalesInvoiceItems");
        builder.Property(x => x.ScannedBarcode).HasMaxLength(128);
        builder.Property(x => x.VariantDescription).HasMaxLength(300);
        builder.HasOne(x => x.Item).WithMany().HasForeignKey(x => x.ItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.ItemUnit).WithMany().HasForeignKey(x => x.ItemUnitId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class InstallmentPlanConfiguration : IEntityTypeConfiguration<InstallmentPlan>
{
    public void Configure(EntityTypeBuilder<InstallmentPlan> builder)
    {
        builder.ToTable("InstallmentPlans");
        builder.HasOne(p => p.SalesInvoice).WithOne(s => s.InstallmentPlan).HasForeignKey<InstallmentPlan>(p => p.SalesInvoiceId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(p => p.Installments).WithOne(i => i.Plan).HasForeignKey(i => i.PlanId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class InstallmentConfiguration : IEntityTypeConfiguration<Installment>
{
    public void Configure(EntityTypeBuilder<Installment> builder)
    {
        builder.ToTable("Installments");
        builder.HasIndex(x => new { x.PlanId, x.Sequence }).IsUnique();
    }
}

public sealed class CustomerPaymentConfiguration : IEntityTypeConfiguration<CustomerPayment>
{
    public void Configure(EntityTypeBuilder<CustomerPayment> builder)
    {
        builder.ToTable("CustomerPayments");
        builder.Property(x => x.Number).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(1000);
        builder.HasIndex(x => x.Number).IsUnique();

        builder.HasOne(x => x.Customer).WithMany(c => c.Payments).HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.JournalEntry).WithMany().HasForeignKey(x => x.JournalEntryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Currency).WithMany().HasForeignKey(x => x.CurrencyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.CashierShift).WithMany().HasForeignKey(x => x.CashierShiftId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(x => x.Allocations).WithOne(a => a.CustomerPayment).HasForeignKey(a => a.CustomerPaymentId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class CustomerPaymentAllocationConfiguration : IEntityTypeConfiguration<CustomerPaymentAllocation>
{
    public void Configure(EntityTypeBuilder<CustomerPaymentAllocation> builder)
    {
        builder.ToTable("CustomerPaymentAllocations");
        builder.HasOne(x => x.SalesInvoice).WithMany().HasForeignKey(x => x.SalesInvoiceId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CustomerLedgerConfiguration : IEntityTypeConfiguration<CustomerLedger>
{
    public void Configure(EntityTypeBuilder<CustomerLedger> builder)
    {
        builder.ToTable("CustomerLedgers");
        builder.Property(x => x.ReferenceNumber).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(500);
        builder.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.CustomerId, x.TransactionDate });
    }
}

public sealed class PaymentAllocationConfiguration : IEntityTypeConfiguration<PaymentAllocation>
{
    public void Configure(EntityTypeBuilder<PaymentAllocation> builder)
    {
        builder.ToTable("PaymentAllocations");
        builder.HasOne(x => x.Payment).WithMany().HasForeignKey(x => x.PaymentId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Invoice).WithMany().HasForeignKey(x => x.InvoiceId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class SalesReturnConfiguration : IEntityTypeConfiguration<SalesReturn>
{
    public void Configure(EntityTypeBuilder<SalesReturn> builder)
    {
        builder.ToTable("SalesReturns");
        builder.Property(s => s.Number).HasMaxLength(50).IsRequired();
        builder.Property(s => s.Notes).HasMaxLength(1000);
        builder.HasIndex(s => s.Number).IsUnique();
        builder.HasOne(s => s.SalesInvoice).WithMany().HasForeignKey(s => s.SalesInvoiceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(s => s.Warehouse).WithMany().HasForeignKey(s => s.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(s => s.Customer).WithMany().HasForeignKey(s => s.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(s => s.Items).WithOne(i => i.SalesReturn).HasForeignKey(i => i.SalesReturnId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class SalesReturnItemConfiguration : IEntityTypeConfiguration<SalesReturnItem>
{
    public void Configure(EntityTypeBuilder<SalesReturnItem> builder)
    {
        builder.ToTable("SalesReturnItems");
        builder.HasOne(x => x.SalesInvoiceItem).WithMany().HasForeignKey(x => x.SalesInvoiceItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Item).WithMany().HasForeignKey(x => x.ItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.ItemUnit).WithMany().HasForeignKey(x => x.ItemUnitId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class SalesDebitNoteConfiguration : IEntityTypeConfiguration<SalesDebitNote>
{
    public void Configure(EntityTypeBuilder<SalesDebitNote> builder)
    {
        builder.ToTable("SalesDebitNotes");
        builder.Property(s => s.Number).HasMaxLength(50).IsRequired();
        builder.Property(s => s.ReasonForIssue).HasMaxLength(500);
        builder.HasIndex(s => s.Number).IsUnique();
        builder.HasOne(s => s.SalesInvoice).WithMany().HasForeignKey(s => s.SalesInvoiceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(s => s.Customer).WithMany().HasForeignKey(s => s.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(s => s.Items).WithOne(i => i.SalesDebitNote).HasForeignKey(i => i.SalesDebitNoteId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class SalesDebitNoteItemConfiguration : IEntityTypeConfiguration<SalesDebitNoteItem>
{
    public void Configure(EntityTypeBuilder<SalesDebitNoteItem> builder)
    {
        builder.ToTable("SalesDebitNoteItems");
        builder.HasOne(x => x.SalesDebitNote).WithMany(s => s.Items).HasForeignKey(x => x.SalesDebitNoteId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.SalesInvoiceItem).WithMany().HasForeignKey(x => x.SalesInvoiceItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Item).WithMany().HasForeignKey(x => x.ItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.ItemUnit).WithMany().HasForeignKey(x => x.ItemUnitId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class SalesCreditNoteConfiguration : IEntityTypeConfiguration<SalesCreditNote>
{
    public void Configure(EntityTypeBuilder<SalesCreditNote> builder)
    {
        builder.ToTable("SalesCreditNotes");
        builder.Property(s => s.Number).HasMaxLength(50).IsRequired();
        builder.Property(s => s.ReasonForIssue).HasMaxLength(500);
        builder.HasIndex(s => s.Number).IsUnique();
        builder.HasOne(s => s.SalesInvoice).WithMany().HasForeignKey(s => s.SalesInvoiceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(s => s.SalesReturn).WithMany().HasForeignKey(s => s.SalesReturnId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(s => s.Customer).WithMany().HasForeignKey(s => s.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(s => s.Items).WithOne(i => i.SalesCreditNote).HasForeignKey(i => i.SalesCreditNoteId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class SalesCreditNoteItemConfiguration : IEntityTypeConfiguration<SalesCreditNoteItem>
{
    public void Configure(EntityTypeBuilder<SalesCreditNoteItem> builder)
    {
        builder.ToTable("SalesCreditNoteItems");
        builder.HasOne(x => x.SalesCreditNote).WithMany(s => s.Items).HasForeignKey(x => x.SalesCreditNoteId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.SalesInvoiceItem).WithMany().HasForeignKey(x => x.SalesInvoiceItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Item).WithMany().HasForeignKey(x => x.ItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.ItemUnit).WithMany().HasForeignKey(x => x.ItemUnitId).OnDelete(DeleteBehavior.Restrict);
    }
}
