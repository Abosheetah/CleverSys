using CleverSys.Domain.Entities;

namespace CleverSys.Domain.Tests;

/// <summary>
/// ربط حساب الأرصدة الافتتاحية في إعدادات المالية.
/// </summary>
public sealed class FinanceDefaultOpeningAccountTests
{
    private static FinanceDefault NewDefaults() => FinanceDefault.Create(
        Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
        Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

    [Fact]
    public void Create_StartsWithNoOpeningBalanceAccount()
    {
        var defaults = NewDefaults();

        Assert.Null(defaults.OpeningBalanceAccountId);
    }

    [Fact]
    public void SetOpeningBalanceAccount_SetsTheAccount()
    {
        var defaults = NewDefaults();
        var accountId = Guid.NewGuid();

        defaults.SetOpeningBalanceAccount(accountId);

        Assert.Equal(accountId, defaults.OpeningBalanceAccountId);
    }

    [Fact]
    public void Update_KeepsOpeningBalanceAccountWhenProvided()
    {
        var defaults = NewDefaults();
        var accountId = Guid.NewGuid();

        defaults.Update(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            null, null, accountId);

        Assert.Equal(accountId, defaults.OpeningBalanceAccountId);
    }
}
