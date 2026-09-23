using CleverSys.App.Policies;
using CleverSys.Domain.Enums;
using Xunit;

namespace CleverSys.ComponentTests.Policies;

public class NavPolicyTests
{
    [Fact]
    public void BasePermissions_Cashier_IncludesSalesAndCustomers_ExcludesFinanceAndSystem()
    {
        var basePerms = NavPolicy.BasePermissions(UserRole.Cashier);

        Assert.True(basePerms.HasFlag(SystemPermission.QuickSale));
        Assert.True(basePerms.HasFlag(SystemPermission.Sales));
        Assert.True(basePerms.HasFlag(SystemPermission.Installments));
        Assert.True(basePerms.HasFlag(SystemPermission.Items));
        Assert.True(basePerms.HasFlag(SystemPermission.CustomerLedger));
        Assert.True(basePerms.HasFlag(SystemPermission.SupplierPayments));

        Assert.False(basePerms.HasFlag(SystemPermission.Purchases));
        Assert.False(basePerms.HasFlag(SystemPermission.Expenses));
        Assert.False(basePerms.HasFlag(SystemPermission.Accounts));
        Assert.False(basePerms.HasFlag(SystemPermission.Reports));
        Assert.False(basePerms.HasFlag(SystemPermission.Users));
        Assert.False(basePerms.HasFlag(SystemPermission.Permissions));
        Assert.False(basePerms.HasFlag(SystemPermission.Settings));
    }

    [Fact]
    public void BasePermissions_Viewer_IsReadOnly_IncludesReports_ExcludesQuickSale()
    {
        var basePerms = NavPolicy.BasePermissions(UserRole.Viewer);

        Assert.True(basePerms.HasFlag(SystemPermission.Sales));
        Assert.True(basePerms.HasFlag(SystemPermission.Customers));
        Assert.True(basePerms.HasFlag(SystemPermission.Reports));
        Assert.True(basePerms.HasFlag(SystemPermission.Notifications));

        Assert.False(basePerms.HasFlag(SystemPermission.QuickSale));
        Assert.False(basePerms.HasFlag(SystemPermission.Purchases));
        Assert.False(basePerms.HasFlag(SystemPermission.Expenses));
        Assert.False(basePerms.HasFlag(SystemPermission.StockTransfers));
        Assert.False(basePerms.HasFlag(SystemPermission.Users));
        Assert.False(basePerms.HasFlag(SystemPermission.Settings));
        Assert.False(AccessRules.RouteAllowed("inventory/transfers", UserRole.Viewer, 0));
    }

    [Fact]
    public void EffectivePermissions_Admin_IsAlwaysAll()
    {
        Assert.Equal(SystemPermission.All, NavPolicy.EffectivePermissions(UserRole.Admin, 0));
        Assert.Equal(SystemPermission.All, NavPolicy.EffectivePermissions(UserRole.Admin, (long)SystemPermission.Sales));
    }

    [Fact]
    public void EffectivePermissions_ExplicitFlags_OverridesRoleDefaults()
    {
        var explicitFlags = SystemPermission.Customers | SystemPermission.CustomerLedger;
        var effective = NavPolicy.EffectivePermissions(UserRole.Cashier, (long)explicitFlags);

        Assert.Equal(explicitFlags, effective);
        Assert.False(effective.HasFlag(SystemPermission.QuickSale));
    }

    [Fact]
    public void EffectivePermissions_None_FallsBackToRoleDefaults()
    {
        var effective = NavPolicy.EffectivePermissions(UserRole.Cashier, 0);
        Assert.Equal(NavPolicy.BasePermissions(UserRole.Cashier), effective);
    }

    [Fact]
    public void CanAccess_FeatureByExplicitFlags()
    {
        var flags = (long)(SystemPermission.AccountsChart | SystemPermission.OpeningBalances);
        Assert.True(NavPolicy.CanAccess(SystemPermission.AccountsChart, UserRole.Cashier, flags));
        Assert.True(NavPolicy.CanAccess(SystemPermission.OpeningBalances, UserRole.Cashier, flags));
        Assert.False(NavPolicy.CanAccess(SystemPermission.Accounts, UserRole.Cashier, flags));
        Assert.False(NavPolicy.CanAccess(SystemPermission.Reports, UserRole.Cashier, flags));
    }
}

public class AccessRulesTests
{
    [Theory]
    [InlineData("quick-sale", SystemPermission.QuickSale)]
    [InlineData("sales", SystemPermission.Sales)]
    [InlineData("sales/084F7C60-0000-0000-0000-000000000000", SystemPermission.Sales)]
    [InlineData("installments", SystemPermission.Installments)]
    [InlineData("purchases/new", SystemPermission.Purchases)]
    [InlineData("purchase-returns", SystemPermission.PurchaseReturns)]
    [InlineData("items/new", SystemPermission.Items)]
    [InlineData("categories", SystemPermission.Categories)]
    [InlineData("inventory/adjustments/new", SystemPermission.InventoryAdjustments)]
    [InlineData("inventory/transfers", SystemPermission.StockTransfers)]
    [InlineData("customers", SystemPermission.Customers)]
    [InlineData("customers/new", SystemPermission.Customers)]
    [InlineData("customer-ledger/084F7C60-0000-0000-0000-000000000000", SystemPermission.CustomerLedger)]
    [InlineData("customer-payments", SystemPermission.CustomerPayments)]
    [InlineData("debit-notes", SystemPermission.DebitNotes)]
    [InlineData("credit-notes", SystemPermission.CreditNotes)]
    [InlineData("suppliers", SystemPermission.Suppliers)]
    [InlineData("supplier-payments/new", SystemPermission.SupplierPayments)]
    [InlineData("expenses", SystemPermission.Expenses)]
    [InlineData("accounts", SystemPermission.Accounts)]
    [InlineData("accounts/chart", SystemPermission.AccountsChart)]
    [InlineData("accounts/opening-balance", SystemPermission.OpeningBalances)]
    [InlineData("shifts", SystemPermission.Shifts)]
    [InlineData("reports", SystemPermission.Reports)]
    [InlineData("reports/treasury", SystemPermission.Reports)]
    [InlineData("notifications", SystemPermission.Notifications)]
    [InlineData("users", SystemPermission.Users)]
    [InlineData("users/edit/084F7C60-0000-0000-0000-000000000000", SystemPermission.Users)]
    [InlineData("permissions", SystemPermission.Permissions)]
    [InlineData("settings", SystemPermission.Settings)]
    [InlineData("settings/profile", SystemPermission.CompanyProfile)]
    [InlineData("settings/receipt-templates", SystemPermission.ReceiptPrinting)]
    [InlineData("settings/print-queue", SystemPermission.ReceiptPrinting)]
    [InlineData("settings/barcode-print", SystemPermission.BarcodePrinting)]
    public void RouteAllowed_GrantedAllExceptFeature_RouteDenied(string route, SystemPermission feature)
    {
        var withoutFeature = (long)(SystemPermission.All & ~feature);
        Assert.False(AccessRules.RouteAllowed(route, UserRole.Cashier, withoutFeature),
            $"{route} must be denied when {feature} is missing");
    }

    [Theory]
    [InlineData("quick-sale", SystemPermission.QuickSale)]
    [InlineData("sales", SystemPermission.Sales)]
    [InlineData("installments", SystemPermission.Installments)]
    [InlineData("purchases", SystemPermission.Purchases)]
    [InlineData("purchase-returns", SystemPermission.PurchaseReturns)]
    [InlineData("items", SystemPermission.Items)]
    [InlineData("categories", SystemPermission.Categories)]
    [InlineData("inventory/adjustments/new", SystemPermission.InventoryAdjustments)]
    [InlineData("inventory/transfers", SystemPermission.StockTransfers)]
    [InlineData("customers", SystemPermission.Customers)]
    [InlineData("customer-ledger/084F7C60-0000-0000-0000-000000000000", SystemPermission.CustomerLedger)]
    [InlineData("customer-payments", SystemPermission.CustomerPayments)]
    [InlineData("debit-notes", SystemPermission.DebitNotes)]
    [InlineData("credit-notes", SystemPermission.CreditNotes)]
    [InlineData("suppliers", SystemPermission.Suppliers)]
    [InlineData("supplier-payments", SystemPermission.SupplierPayments)]
    [InlineData("expenses", SystemPermission.Expenses)]
    [InlineData("accounts", SystemPermission.Accounts)]
    [InlineData("accounts/chart", SystemPermission.AccountsChart)]
    [InlineData("accounts/opening-balance", SystemPermission.OpeningBalances)]
    [InlineData("shifts", SystemPermission.Shifts)]
    [InlineData("reports", SystemPermission.Reports)]
    [InlineData("notifications", SystemPermission.Notifications)]
    [InlineData("users", SystemPermission.Users)]
    [InlineData("permissions", SystemPermission.Permissions)]
    [InlineData("settings", SystemPermission.Settings)]
    [InlineData("settings/profile", SystemPermission.CompanyProfile)]
    [InlineData("settings/receipt-templates", SystemPermission.ReceiptPrinting)]
    [InlineData("settings/barcode-print", SystemPermission.BarcodePrinting)]
    public void RouteAllowed_GrantedOnlyFeature_RouteAllowed(string route, SystemPermission feature)
    {
        Assert.True(AccessRules.RouteAllowed(route, UserRole.Cashier, (long)feature),
            $"{route} must be allowed when {feature} is granted");
    }

    [Theory]
    [InlineData("permissions", SystemPermission.Permissions, SystemPermission.Users)]
    [InlineData("settings/profile", SystemPermission.CompanyProfile, SystemPermission.Settings)]
    [InlineData("settings/receipt-templates", SystemPermission.ReceiptPrinting, SystemPermission.Settings)]
    [InlineData("customer-ledger/084F7C60-0000-0000-0000-000000000000", SystemPermission.CustomerLedger, SystemPermission.Customers)]
    [InlineData("accounts/chart", SystemPermission.AccountsChart, SystemPermission.Accounts)]
    [InlineData("installments", SystemPermission.Installments, SystemPermission.Sales)]
    [InlineData("purchase-returns", SystemPermission.PurchaseReturns, SystemPermission.Purchases)]
    [InlineData("categories", SystemPermission.Categories, SystemPermission.Items)]
    public void RouteAllowed_SiblingModuleGranted_DoesNotOpenSpecificFeature(string route, SystemPermission feature, SystemPermission sibling)
    {
        Assert.False(AccessRules.RouteAllowed(route, UserRole.Cashier, (long)sibling),
            $"{route} must require {feature} even when sibling {sibling} is granted");
    }

    [Fact]
    public void RouteAllowed_HomeLoginAndNotFound_AlwaysAllowed()
    {
        Assert.True(AccessRules.RouteAllowed("", UserRole.Viewer, 0));
        Assert.True(AccessRules.RouteAllowed("/", UserRole.Viewer, 0));
        Assert.True(AccessRules.RouteAllowed("login", UserRole.Viewer, 0));
        Assert.True(AccessRules.RouteAllowed("not-found", UserRole.Viewer, 0));
    }

    [Fact]
    public void RouteAllowed_UnknownRoute_Denied()
    {
        Assert.False(AccessRules.RouteAllowed("does-not-exist", UserRole.Cashier, (long)SystemPermission.All));
        Assert.False(AccessRules.RouteAllowed("archive", UserRole.Cashier, (long)SystemPermission.All));
    }

    [Fact]
    public void RouteAllowed_UnknownSettingsSubRoute_TreatedAsSettings()
    {
        Assert.True(AccessRules.RouteAllowed("settings/unknown", UserRole.Cashier, (long)SystemPermission.Settings));
        Assert.False(AccessRules.RouteAllowed("settings/unknown", UserRole.Cashier, (long)SystemPermission.Users));
    }
}