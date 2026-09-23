using CleverSys.Domain.Enums;

namespace CleverSys.App.Policies;

/// <summary>
/// دليل الصلاحيات — صلاحية لكل شاشة/فيتشر في النظام (Security Roles بامتيازات لكل وحدة في D365،
/// Role Profiles لكل مستخدم في ERPNext). القاعدة: الأدمن له كل شيء دائمًا؛
/// ولأي مستخدم آخر الصلاحيات المصرَّحة له (إن عُدّلت) أو صلاحيات دوره الافتراضية.
/// </summary>
public static class NavPolicy
{
    /// <summary>الصلاحيات الافتراضية لكل دور — تُطبَّق عندما لا توجد صلاحيات صريحة للمستخدم (None).</summary>
    public static SystemPermission BasePermissions(UserRole role) => role switch
    {
        UserRole.Admin => SystemPermission.All,
        UserRole.Manager => SystemPermission.All,
        UserRole.Cashier => SystemPermission.QuickSale | SystemPermission.Sales | SystemPermission.Installments
                          | SystemPermission.Items | SystemPermission.Categories | SystemPermission.InventoryAdjustments
                          | SystemPermission.Customers | SystemPermission.CustomerLedger | SystemPermission.CustomerPayments
                          | SystemPermission.DebitNotes | SystemPermission.CreditNotes
                          | SystemPermission.Suppliers | SystemPermission.SupplierPayments
                          | SystemPermission.Shifts,
        UserRole.Viewer => SystemPermission.Sales | SystemPermission.Installments
                         | SystemPermission.Items | SystemPermission.Categories | SystemPermission.InventoryAdjustments
                         | SystemPermission.Customers | SystemPermission.CustomerLedger | SystemPermission.CustomerPayments
                         | SystemPermission.DebitNotes | SystemPermission.CreditNotes
                         | SystemPermission.Suppliers | SystemPermission.SupplierPayments
                         | SystemPermission.Shifts | SystemPermission.Reports | SystemPermission.Notifications,
        _ => SystemPermission.None,
    };

    /// <summary>الصلاحيات الفعلية المخوَّل بها المستخدم (أدمن = الكل حتى لو عُدّلت صلاحياته).</summary>
    public static SystemPermission EffectivePermissions(UserRole role, long permissionFlags)
    {
        if (role == UserRole.Admin)
        {
            return SystemPermission.All;
        }

        var explicitFlags = (SystemPermission)permissionFlags;
        return explicitFlags != SystemPermission.None
            ? explicitFlags
            : BasePermissions(role);
    }

    /// <summary>هل يملك المستخدم صلاحية الوصول لفيتشر/شاشة معينة؟</summary>
    public static bool CanAccess(SystemPermission feature, UserRole role, long permissionFlags)
    {
        if (role == UserRole.Admin)
        {
            return true;
        }

        return EffectivePermissions(role, permissionFlags).HasFlag(feature);
    }
}

public static class AccessRules
{
    public static bool RouteAllowed(string route, UserRole role, long permissionFlags)
    {
        if (string.IsNullOrWhiteSpace(route) || route == "login")
        {
            return true;
        }

        var normalized = route.TrimStart('/');
        if (normalized.Length == 0 || normalized == "not-found")
        {
            return true;
        }

        var feature = RouteToFeature(normalized);
        return feature is not null && NavPolicy.CanAccess(feature.Value, role, permissionFlags);
    }

    private static SystemPermission? RouteToFeature(string route)
    {
        var parts = route.ToLowerInvariant().Split('/');
        var p0 = parts[0];
        var p1 = parts.Length > 1 ? parts[1] : string.Empty;

        return (p0, p1) switch
        {
            ("quick-sale", _) => SystemPermission.QuickSale,
            ("sales", _) => SystemPermission.Sales,
            ("installments", _) => SystemPermission.Installments,
            ("purchases", _) => SystemPermission.Purchases,
            ("purchase-returns", _) => SystemPermission.PurchaseReturns,
            ("items", _) => SystemPermission.Items,
            ("categories", _) => SystemPermission.Categories,
            ("inventory", _) => SystemPermission.InventoryAdjustments,
            ("customers", _) => SystemPermission.Customers,
            ("customer-ledger", _) => SystemPermission.CustomerLedger,
            ("customer-payments", _) => SystemPermission.CustomerPayments,
            ("debit-notes", _) => SystemPermission.DebitNotes,
            ("credit-notes", _) => SystemPermission.CreditNotes,
            ("suppliers", _) => SystemPermission.Suppliers,
            ("supplier-payments", _) => SystemPermission.SupplierPayments,
            ("expenses", _) => SystemPermission.Expenses,
            ("accounts", "chart") => SystemPermission.AccountsChart,
            ("accounts", "opening-balance") => SystemPermission.OpeningBalances,
            ("accounts", _) => SystemPermission.Accounts,
            ("shifts", _) => SystemPermission.Shifts,
            ("reports", _) => SystemPermission.Reports,
            ("notifications", _) => SystemPermission.Notifications,
            ("users", _) => SystemPermission.Users,
            ("permissions", _) => SystemPermission.Permissions,
            ("settings", "profile") => SystemPermission.CompanyProfile,
            ("settings", "receipt-templates") => SystemPermission.ReceiptPrinting,
            ("settings", "print-queue") => SystemPermission.ReceiptPrinting,
            ("settings", "barcode-print") => SystemPermission.BarcodePrinting,
            ("settings", "license") => SystemPermission.Settings,
            ("settings", _) => SystemPermission.Settings,
            _ => null,
        };
    }
}