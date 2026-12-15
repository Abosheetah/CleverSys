using CleverSys.Domain.Enums;

namespace CleverSys.App.Policies;

/// <summary>مجموعات الفيتشرز المعروضة في إدارة الصلاحيات.</summary>
public enum FeatureGroup
{
    Sales, Purchases, Inventory, Customers, Suppliers, Finance, Management, System,
}

/// <summary>فيتشر/شاشة واحدة في النظام مع مجموعة العرض والاسم العربي.</summary>
public sealed record FeaturePermission(SystemPermission Flag, string Label, FeatureGroup Group);

/// <summary>
/// كتالوج شاشات النظام كاملاً — كل شاشة/فيتشر بصلاحية مستقلة لكل موظف، مجمَّعة حسب الوحدة.
/// </summary>
public static class PermissionsList
{
    public static readonly FeaturePermission[] Options =
    {
        // المبيعات
        new(SystemPermission.QuickSale, "نقطة البيع", FeatureGroup.Sales),
        new(SystemPermission.Sales, "فواتير البيع", FeatureGroup.Sales),
        new(SystemPermission.Installments, "التقسيط", FeatureGroup.Sales),

        // المشتريات
        new(SystemPermission.Purchases, "فواتير الشراء", FeatureGroup.Purchases),
        new(SystemPermission.PurchaseReturns, "مردودات الشراء", FeatureGroup.Purchases),

        // المنتجات والمخزون
        new(SystemPermission.Items, "الأصناف", FeatureGroup.Inventory),
        new(SystemPermission.DeactivateItems, "إيقاف/تفعيل الأصناف", FeatureGroup.Inventory),
        new(SystemPermission.ViewItemCost, "تكلفة الصنف وهامشه", FeatureGroup.Inventory),
        new(SystemPermission.Categories, "التصنيفات", FeatureGroup.Inventory),
        new(SystemPermission.InventoryAdjustments, "تسوية الجرد", FeatureGroup.Inventory),
        new(SystemPermission.StockTransfers, "تحويل المخزون", FeatureGroup.Inventory),

        // العملاء
        new(SystemPermission.Customers, "بيانات العملاء", FeatureGroup.Customers),
        new(SystemPermission.CustomerLedger, "كشف حساب عميل", FeatureGroup.Customers),
        new(SystemPermission.CustomerPayments, "سندات القبض", FeatureGroup.Customers),
        new(SystemPermission.DebitNotes, "إشعارات المدين", FeatureGroup.Customers),
        new(SystemPermission.CreditNotes, "إشعارات الدائن", FeatureGroup.Customers),

        // الموردون
        new(SystemPermission.Suppliers, "بيانات الموردين", FeatureGroup.Suppliers),
        new(SystemPermission.SupplierPayments, "سندات الصرف", FeatureGroup.Suppliers),

        // المالية
        new(SystemPermission.Expenses, "المصاريف", FeatureGroup.Finance),
        new(SystemPermission.Accounts, "الحسابات والقيود", FeatureGroup.Finance),
        new(SystemPermission.AccountsChart, "شجرة الحسابات", FeatureGroup.Finance),
        new(SystemPermission.OpeningBalances, "الأرصدة الافتتاحية", FeatureGroup.Finance),

        // الإدارة
        new(SystemPermission.Shifts, "الورديات", FeatureGroup.Management),
        new(SystemPermission.Reports, "التقارير", FeatureGroup.Management),
        new(SystemPermission.Notifications, "الإشعارات", FeatureGroup.Management),

        // النظام والإعدادات
        new(SystemPermission.Users, "الموظفون", FeatureGroup.System),
        new(SystemPermission.Permissions, "إدارة الصلاحيات", FeatureGroup.System),
        new(SystemPermission.Settings, "الإعدادات العامة", FeatureGroup.System),
        new(SystemPermission.CompanyProfile, "بيانات الشركة", FeatureGroup.System),
        new(SystemPermission.ReceiptPrinting, "قوالب الإيصالات والطباعة", FeatureGroup.System),
        new(SystemPermission.BarcodePrinting, "ملصقات الباركود", FeatureGroup.System),
    };

    public static IEnumerable<FeaturePermission> For(FeatureGroup group) =>
        Options.Where(o => o.Group == group);

    /// <summary>الأقسام مرتبة مع فيتشرات كل قسم.</summary>
    public static (FeatureGroup Group, FeaturePermission[] Features)[] Sections =>
        Enum.GetValues<FeatureGroup>()
            .Select(g => (g, For(g).ToArray()))
            .ToArray();

    public static string Label(SystemPermission flag) =>
        Options.FirstOrDefault(o => o.Flag == flag)?.Label ?? flag.ToString();

    public static string GroupLabel(FeatureGroup group) => group switch
    {
        FeatureGroup.Sales => "المبيعات",
        FeatureGroup.Purchases => "المشتريات",
        FeatureGroup.Inventory => "المنتجات والمخزون",
        FeatureGroup.Customers => "العملاء",
        FeatureGroup.Suppliers => "الموردون",
        FeatureGroup.Finance => "المالية والحسابات",
        FeatureGroup.Management => "الإدارة",
        FeatureGroup.System => "النظام والإعدادات",
        _ => group.ToString(),
    };
}

