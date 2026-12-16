using System.Collections.Concurrent;
using System.Reflection;
using CleverSys.Application.Abstractions;
using CleverSys.Domain.Enums;

namespace CleverSys.Application.Common.Behaviors;

public enum GateDecisionKind
{
    /// <summary>أمر داخلي لا يخضع لبوابة المستخدم.</summary>
    System,

    /// <summary>للمالك أو الأدمن فقط.</summary>
    AdminOnly,

    /// <summary>صلاحية أو أكثر، وأي واحدة منها تكفي.</summary>
    Permissions,

    /// <summary>لم تُحدَّد له صلاحية — يُرفض (فشل مغلق) حتى تُضاف.</summary>
    Unmapped,
}

public readonly record struct GateDecision(GateDecisionKind Kind, IReadOnlyList<SystemPermission> Permissions)
{
    public static readonly GateDecision System = new(GateDecisionKind.System, Array.Empty<SystemPermission>());
    public static readonly GateDecision AdminOnly = new(GateDecisionKind.AdminOnly, Array.Empty<SystemPermission>());
    public static readonly GateDecision Unmapped = new(GateDecisionKind.Unmapped, Array.Empty<SystemPermission>());

    public static GateDecision For(params SystemPermission[] permissions) => new(GateDecisionKind.Permissions, permissions);
}

/// <summary>
/// يحدد الصلاحية المطلوبة لكل أمر كتابة. الترتيب:
/// ١) سمة <see cref="NoPermissionGateAttribute"/>، ٢) قائمة الأوامر الداخلية،
/// ٣) سمة <see cref="RequiresPermissionAttribute"/>، ٤) استثناء بالاسم،
/// ٥) صلاحية الوحدة من مساحة الاسم، وإلا يُرفض الأمر.
/// </summary>
public static class CommandPermissionMap
{
    /// <summary>أوامر لا تخضع لبوابة المستخدم.</summary>
    private static readonly HashSet<string> SystemCommands = new(StringComparer.Ordinal)
    {
        "LoginCommand",
        "StartPrintJobCommand",
        "CompletePrintJobCommand",
        "FailPrintJobCommand",
    };

    /// <summary>استثناءات بالاسم عندما لا تكفي صلاحية الوحدة أو تخدم الأمر شاشة أخرى.</summary>
    private static readonly Dictionary<string, GateDecision> NameOverrides = new(StringComparer.Ordinal)
    {
        // الإشعارات المدينة والدائنة تشترك في مجلد واحد
        ["PostCreditNoteCommand"] = GateDecision.For(SystemPermission.CreditNotes),
        ["ReverseCreditNoteCommand"] = GateDecision.For(SystemPermission.CreditNotes),
        ["SettleCreditNoteCommand"] = GateDecision.For(SystemPermission.CreditNotes),
        ["PostDebitNoteCommand"] = GateDecision.For(SystemPermission.DebitNotes),
        ["ReverseDebitNoteCommand"] = GateDecision.For(SystemPermission.DebitNotes),
        ["SettleDebitNoteCommand"] = GateDecision.For(SystemPermission.DebitNotes),

        // إدارة الصلاحيات شاشة مستقلة عن إدارة الموظفين
        ["UpdateUserPermissionsCommand"] = GateDecision.For(SystemPermission.Permissions),

        // التصنيفات لها صلاحية مستقلة رغم أنها في مجلد البيانات الأساسية
        ["CreateCategoryCommand"] = GateDecision.For(SystemPermission.Categories),

        // الترحيل الافتتاحي للحسابات صلاحية مستقلة
        ["PostOpeningBalanceCommand"] = GateDecision.For(SystemPermission.OpeningBalances),

        // شاشة الإعدادات تعدّل حساب نوع المصروف
        ["UpdateExpenseTypeAccountCommand"] = GateDecision.For(SystemPermission.Settings),

        // الطباعة: المستندات والملصقات صلاحيتان، وقوالب الملصقات والطابعات تحت الإعدادات
        ["EnqueuePrintJobCommand"] = GateDecision.For(SystemPermission.ReceiptPrinting),
        ["ReprintPrintJobCommand"] = GateDecision.For(SystemPermission.ReceiptPrinting),
        ["RetryPrintJobCommand"] = GateDecision.For(SystemPermission.ReceiptPrinting),
        ["EnqueueBarcodePrintCommand"] = GateDecision.For(SystemPermission.BarcodePrinting),
        ["BulkEnqueueBarcodePrintCommand"] = GateDecision.For(SystemPermission.BarcodePrinting),
        ["CreateLabelTemplateCommand"] = GateDecision.For(SystemPermission.Settings),
        ["UpdateLabelTemplateCommand"] = GateDecision.For(SystemPermission.Settings),
        ["ToggleLabelTemplateCommand"] = GateDecision.For(SystemPermission.Settings),
        ["CreatePrinterConfigurationCommand"] = GateDecision.For(SystemPermission.Settings),
        ["UpdatePrinterConfigurationCommand"] = GateDecision.For(SystemPermission.Settings),
        ["TogglePrinterConfigurationCommand"] = GateDecision.For(SystemPermission.Settings),

        // الترخيص للمالك فقط
        ["ActivateLicenseCommand"] = GateDecision.AdminOnly,

        // الميزان الرقمي: شاشة إعدادات (الموديول مرشح للإزالة)
        ["UpdateDigitalScaleSettingsCommand"] = GateDecision.For(SystemPermission.Settings),
    };

    /// <summary>صلاحية كل وحدة، مطابقة لما تعرضه القائمة الجانبية.</summary>
    private static readonly Dictionary<string, GateDecision> ModuleMap = new(StringComparer.Ordinal)
    {
        ["Auth"] = GateDecision.For(SystemPermission.Users),
        ["Users"] = GateDecision.For(SystemPermission.Users),
        ["Items"] = GateDecision.For(SystemPermission.Items),
        ["BaseData"] = GateDecision.For(SystemPermission.Settings),
        ["CompanyProfile"] = GateDecision.For(SystemPermission.CompanyProfile),
        ["Customers"] = GateDecision.For(SystemPermission.Customers),
        ["CustomerLedgerModule"] = GateDecision.For(SystemPermission.CustomerLedger),
        ["CustomerPayments"] = GateDecision.For(SystemPermission.CustomerPayments),
        ["SupplierLedgerModule"] = GateDecision.For(SystemPermission.Suppliers),
        ["Suppliers"] = GateDecision.For(SystemPermission.Suppliers),
        ["SupplierPayments"] = GateDecision.For(SystemPermission.SupplierPayments),
        ["Expenses"] = GateDecision.For(SystemPermission.Expenses),
        ["Accounts"] = GateDecision.For(SystemPermission.Accounts),
        ["Periods"] = GateDecision.For(SystemPermission.Accounts),
        ["Treasury"] = GateDecision.For(SystemPermission.Reports),
        ["Shifts"] = GateDecision.For(SystemPermission.Shifts),
        ["Installments"] = GateDecision.For(SystemPermission.Installments),
        ["Sales"] = GateDecision.For(SystemPermission.QuickSale, SystemPermission.Sales),
        ["SalesNotes"] = GateDecision.For(SystemPermission.CreditNotes, SystemPermission.DebitNotes),
        ["Purchases"] = GateDecision.For(SystemPermission.Purchases),
        ["PurchaseReturns"] = GateDecision.For(SystemPermission.PurchaseReturns),
        ["StockTransfers"] = GateDecision.For(SystemPermission.StockTransfers),
        ["StockMovements"] = GateDecision.For(SystemPermission.Reports),
        ["InventoryAdjustments"] = GateDecision.For(SystemPermission.InventoryAdjustments),
        ["Printing"] = GateDecision.For(SystemPermission.Settings),
        ["ReceiptTemplates"] = GateDecision.For(SystemPermission.ReceiptPrinting),
        ["Notifications"] = GateDecision.For(SystemPermission.Notifications),
        ["Licensing"] = GateDecision.AdminOnly,
        ["Lookups"] = GateDecision.For(SystemPermission.Reports),
        ["DigitalScale"] = GateDecision.For(SystemPermission.Settings),
        ["Reports"] = GateDecision.For(SystemPermission.Reports),
    };

    private static readonly ConcurrentDictionary<Type, GateDecision> Cache = new();

    public static GateDecision Resolve(Type requestType) => Cache.GetOrAdd(requestType, ResolveCore);

    /// <summary>هل هذا النوع أمر كتابة يخضع للبوابة؟</summary>
    public static bool IsCommand(Type requestType) =>
        requestType.Name.EndsWith("Command", StringComparison.Ordinal);

    public static IReadOnlyDictionary<string, GateDecision> Modules => ModuleMap;

    private static GateDecision ResolveCore(Type requestType)
    {
        if (requestType.GetCustomAttribute<NoPermissionGateAttribute>() is not null)
        {
            return GateDecision.System;
        }

        if (SystemCommands.Contains(requestType.Name))
        {
            return GateDecision.System;
        }

        var explicitPermission = requestType.GetCustomAttribute<RequiresPermissionAttribute>();
        if (explicitPermission is not null)
        {
            return new GateDecision(GateDecisionKind.Permissions, explicitPermission.Permissions);
        }

        if (NameOverrides.TryGetValue(requestType.Name, out var overridden))
        {
            return overridden;
        }

        var module = ModuleOf(requestType);
        if (module is not null && ModuleMap.TryGetValue(module, out var moduleDecision))
        {
            return moduleDecision;
        }

        return GateDecision.Unmapped;
    }

    /// <summary>اسم الوحدة من مساحة الاسم: CleverSys.Application.Features.&lt;Module&gt;...</summary>
    private static string? ModuleOf(Type requestType)
    {
        var parts = requestType.Namespace?.Split('.');
        if (parts is null)
        {
            return null;
        }

        for (var i = 0; i < parts.Length - 1; i++)
        {
            if (parts[i] == "Features")
            {
                return parts[i + 1];
            }
        }

        return null;
    }
}
