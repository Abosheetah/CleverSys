using CleverSys.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleverSys.Infrastructure.Persistence.Configurations;

public sealed class ExpenseTypeConfiguration : IEntityTypeConfiguration<ExpenseType>
{
    public void Configure(EntityTypeBuilder<ExpenseType> builder)
    {
        builder.ToTable("ExpenseTypes");
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.HasIndex(x => x.Name).IsUnique();

        builder.HasOne(x => x.Account)
            .WithMany()
            .HasForeignKey(x => x.AccountId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ExpenseConfiguration : IEntityTypeConfiguration<Expense>
{
    public void Configure(EntityTypeBuilder<Expense> builder)
    {
        builder.ToTable("Expenses");
        builder.Property(x => x.Description).HasMaxLength(500);
        builder.Property(x => x.ReceiptNumber).HasMaxLength(100);
        builder.HasIndex(x => x.ExpenseDate);

        builder.HasOne(x => x.ExpenseType)
            .WithMany()
            .HasForeignKey(x => x.ExpenseTypeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.CashierShift)
            .WithMany()
            .HasForeignKey(x => x.CashierShiftId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CashierShiftConfiguration : IEntityTypeConfiguration<CashierShift>
{
    public void Configure(EntityTypeBuilder<CashierShift> builder)
    {
        builder.ToTable("CashierShifts");
        builder.Property(x => x.Notes).HasMaxLength(500);
        builder.Property(x => x.DifferenceReason).HasMaxLength(CashierShift.DifferenceReasonMaxLength);
        builder.Property(x => x.ForceClosedBy).HasMaxLength(100);

        builder.HasOne(x => x.Cashier)
            .WithMany(u => u.Shifts)
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class AccountConfiguration : IEntityTypeConfiguration<Account>
{
    public void Configure(EntityTypeBuilder<Account> builder)
    {
        builder.ToTable("Accounts");
        builder.Property(a => a.Code).HasMaxLength(50).IsRequired();
        builder.Property(a => a.Name).HasMaxLength(300).IsRequired();
        builder.HasIndex(a => a.Code).IsUnique();

        builder.HasOne(a => a.Parent)
            .WithMany(a => a.Children)
            .HasForeignKey(a => a.ParentId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class JournalEntryConfiguration : IEntityTypeConfiguration<JournalEntry>
{
    public void Configure(EntityTypeBuilder<JournalEntry> builder)
    {
        builder.ToTable("JournalEntries");
        builder.Property(j => j.Number).HasMaxLength(50).IsRequired();
        builder.Property(j => j.Description).HasMaxLength(1000);
        builder.Property(j => j.SourceNumber).HasMaxLength(50);
        builder.HasIndex(j => j.Number).IsUnique();
        builder.HasIndex(j => new { j.SourceType, j.SourceId })
            .IsUnique()
            .HasFilter("[SourceId] IS NOT NULL");

        builder.HasMany(j => j.Lines)
            .WithOne(l => l.Entry)
            .HasForeignKey(l => l.EntryId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class JournalEntryLineConfiguration : IEntityTypeConfiguration<JournalEntryLine>
{
    public void Configure(EntityTypeBuilder<JournalEntryLine> builder)
    {
        builder.ToTable("JournalEntryLines");
        builder.Property(l => l.Description).HasMaxLength(1000);

        builder.HasOne(l => l.Account)
            .WithMany()
            .HasForeignKey(l => l.AccountId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(l => l.Customer)
            .WithMany()
            .HasForeignKey(l => l.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(l => l.Supplier)
            .WithMany()
            .HasForeignKey(l => l.SupplierId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(l => l.CustomerId);
        builder.HasIndex(l => l.SupplierId);
    }
}

public sealed class FinanceDefaultConfiguration : IEntityTypeConfiguration<FinanceDefault>
{
    public void Configure(EntityTypeBuilder<FinanceDefault> builder)
    {
        builder.ToTable("FinanceDefaults");
    }
}

public sealed class AccountingPeriodSettingConfiguration : IEntityTypeConfiguration<AccountingPeriodSetting>
{
    public void Configure(EntityTypeBuilder<AccountingPeriodSetting> builder)
    {
        builder.ToTable("AccountingPeriodSettings");
    }
}