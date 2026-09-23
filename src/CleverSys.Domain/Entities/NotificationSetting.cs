using CleverSys.Domain.Common;
using CleverSys.Domain.Enums;

namespace CleverSys.Domain.Entities;

/// <summary>
/// إعدادات الإشعارات — صف واحد يحمل عدد الأيام قبل الاستحقاق التي يُبعث قبلها الإشعار،
/// وتفعيل رسائل الواتساب مع رقم واتساب الأدمن ونص قالب الرسالة،
/// وإعدادات الإرسال المباشر عبر مزوّد واتساب وسيط (UltraMsg / Green API).
/// </summary>
public class NotificationSetting : AuditableEntity
{
    public const int DefaultLeadDays = 1;

    public const string DefaultWhatsAppMessageTemplate =
        "السلام عليكم {customer}، نود تذكيركم بقسط فاتورة {invoice} بمبلغ {amount} ج.م. مستحق يوم {dueDate}. برجاء سداده في موعده. شكرًا لكم.";

    public int InstallmentLeadDays { get; private set; } = DefaultLeadDays;

    public bool WhatsAppEnabled { get; private set; }

    public string? AdminWhatsAppNumber { get; private set; }

    public string? WhatsAppMessageTemplate { get; private set; } = DefaultWhatsAppMessageTemplate;

    public bool WhatsAppDirectEnabled { get; private set; }

    public WhatsAppProvider WhatsAppProvider { get; private set; } = WhatsAppProvider.UltraMsg;

    public string? WhatsAppInstanceId { get; private set; }

    public string? WhatsAppApiToken { get; private set; }

    public string? WhatsAppCountryCode { get; private set; } = "20";

    protected NotificationSetting()
    {
    }

    private NotificationSetting(
        int installmentLeadDays,
        bool whatsAppEnabled,
        string? adminWhatsAppNumber,
        string? whatsAppMessageTemplate,
        bool whatsAppDirectEnabled,
        WhatsAppProvider whatsAppProvider,
        string? whatsAppInstanceId,
        string? whatsAppApiToken,
        string? whatsAppCountryCode)
    {
        InstallmentLeadDays = NormalizeLeadDays(installmentLeadDays);
        WhatsAppEnabled = whatsAppEnabled;
        AdminWhatsAppNumber = NormalizeAdminNumber(adminWhatsAppNumber);
        WhatsAppMessageTemplate = NormalizeTemplate(whatsAppMessageTemplate);
        WhatsAppDirectEnabled = whatsAppDirectEnabled;
        WhatsAppProvider = whatsAppProvider;
        WhatsAppInstanceId = NormalizeInstanceId(whatsAppInstanceId);
        WhatsAppApiToken = NormalizeToken(whatsAppApiToken);
        WhatsAppCountryCode = NormalizeCountryCode(whatsAppCountryCode);
    }

    public static NotificationSetting Create(
        int installmentLeadDays,
        bool whatsAppEnabled = false,
        string? adminWhatsAppNumber = null,
        string? whatsAppMessageTemplate = null,
        bool whatsAppDirectEnabled = false,
        WhatsAppProvider whatsAppProvider = WhatsAppProvider.UltraMsg,
        string? whatsAppInstanceId = null,
        string? whatsAppApiToken = null,
        string? whatsAppCountryCode = null)
    {
        return new NotificationSetting(
            NormalizeLeadDays(installmentLeadDays),
            whatsAppEnabled,
            NormalizeAdminNumber(adminWhatsAppNumber),
            NormalizeTemplate(whatsAppMessageTemplate),
            whatsAppDirectEnabled,
            whatsAppProvider,
            NormalizeInstanceId(whatsAppInstanceId),
            NormalizeToken(whatsAppApiToken),
            NormalizeCountryCode(whatsAppCountryCode));
    }

    public void SetInstallmentLeadDays(int installmentLeadDays)
    {
        InstallmentLeadDays = NormalizeLeadDays(installmentLeadDays);
        Touch();
    }

    public void SetWhatsAppSettings(bool whatsAppEnabled, string? adminWhatsAppNumber, string? whatsAppMessageTemplate)
    {
        WhatsAppEnabled = whatsAppEnabled;
        AdminWhatsAppNumber = NormalizeAdminNumber(adminWhatsAppNumber);
        WhatsAppMessageTemplate = NormalizeTemplate(whatsAppMessageTemplate);
        Touch();
    }

    public void SetWhatsAppDirectSettings(
        bool directEnabled,
        WhatsAppProvider provider,
        string? instanceId,
        string? apiToken,
        string? countryCode)
    {
        WhatsAppDirectEnabled = directEnabled;
        WhatsAppProvider = provider;
        WhatsAppInstanceId = NormalizeInstanceId(instanceId);
        WhatsAppApiToken = NormalizeToken(apiToken);
        WhatsAppCountryCode = NormalizeCountryCode(countryCode);
        Touch();
    }

    private static int NormalizeLeadDays(int value) => Math.Clamp(value, 0, 365);

    private static string? NormalizeAdminNumber(string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? null
            : new string(value.Where(c => char.IsDigit(c) || c == '+').ToArray());

    private static string? NormalizeInstanceId(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string? NormalizeToken(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string? NormalizeCountryCode(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var digits = new string(value.Where(char.IsDigit).ToArray());
        return digits.Length == 0 ? null : digits;
    }

    private static string NormalizeTemplate(string? value) =>
        string.IsNullOrWhiteSpace(value) ? DefaultWhatsAppMessageTemplate : value.Trim();
}