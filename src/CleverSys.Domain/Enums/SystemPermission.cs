namespace CleverSys.Domain.Enums;

/// <summary>
/// صلاحيات النظام على مستوى الشاشة/الفيتشر — لكل شاشة صلاحية مستقلة يمكن منحها أو منعها لكل موظف.
/// القيمة 0 (None) تعني "اتبع الصلاحيات الافتراضية لدور الموظف".
/// الأدمن دائماً له الصلاحية الكاملة بغضّ النظر عن هذه القيمة.
/// </summary>
[Flags]
public enum SystemPermission : long
{
    None = 0,

    // المبيعات
    QuickSale = 1 << 0,          // نقطة البيع (عمل فوري بدون فاتورة)
    Sales = 1 << 1,              // فواتير البيع + إرجاعات المبيعات
    Installments = 1 << 2,       // التقسيط

    // المشتريات
    Purchases = 1 << 3,          // فواتير الشراء
    PurchaseReturns = 1 << 4,    // مردودات الشراء

    // المنتجات والمخزون
    Items = 1 << 5,              // الأصناف
    Categories = 1 << 6,         // التصنيفات
    InventoryAdjustments = 1 << 7, // تسوية الجرد

    // العملاء
    Customers = 1 << 8,          // بيانات العملاء
    CustomerLedger = 1 << 9,     // كشوف حسابات العملاء
    CustomerPayments = 1 << 10,  // سندات القبض
    DebitNotes = 1 << 11,        // إشعارات المدين
    CreditNotes = 1 << 12,       // إشعارات الدائن

    // الموردون
    Suppliers = 1 << 13,         // بيانات الموردين
    SupplierPayments = 1 << 14,  // سندات الصرف

    // المالية
    Expenses = 1 << 15,          // المصاريف
    Accounts = 1 << 16,          // الحسابات والقيود
    AccountsChart = 1 << 17,     // شجرة الحسابات
    OpeningBalances = 1 << 18,   // الأرصدة الافتتاحية

    // الإدارة
    Shifts = 1 << 19,            // الورديات
    Reports = 1 << 20,           // التقارير
    Notifications = 1 << 21,     // الإشعارات

    // النظام والإعدادات
    Users = 1 << 22,             // إدارة الموظفين
    Permissions = 1 << 23,       // إدارة الصلاحيات
    Settings = 1 << 24,          // الإعدادات العامة
    CompanyProfile = 1 << 25,    // بيانات الشركة
    ReceiptPrinting = 1 << 26,   // قوالب الإيصالات وقائمة الطباعة
    BarcodePrinting = 1 << 27,   // ملصقات الباركود

    All = QuickSale | Sales | Installments | Purchases | PurchaseReturns
        | Items | Categories | InventoryAdjustments
        | Customers | CustomerLedger | CustomerPayments | DebitNotes | CreditNotes
        | Suppliers | SupplierPayments
        | Expenses | Accounts | AccountsChart | OpeningBalances
        | Shifts | Reports | Notifications
        | Users | Permissions | Settings | CompanyProfile | ReceiptPrinting | BarcodePrinting,
}