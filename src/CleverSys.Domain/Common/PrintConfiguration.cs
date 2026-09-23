using CleverSys.Domain.Enums;

namespace CleverSys.Domain.Common;

/// <summary>
/// افتراضيات الطباعة متعددة، تُحمل في ملف الشركة ويُورثها كل فرع/مستند ما لم تُتجاوز.
/// </summary>
public sealed record PrintConfiguration(
    PrintTrigger DefaultPrintTrigger,
    ReceiptTemplateType DefaultTemplateType,
    int DefaultCopies) : ValueObject
{
    public static readonly PrintConfiguration Default = new(
        PrintTrigger.PromptBeforePrint,
        ReceiptTemplateType.Thermal80,
        DefaultCopiesValue);

    public const int DefaultCopiesValue = 1;
    public const int MaxCopies = 5;

    public static PrintConfiguration Create(
        PrintTrigger trigger,
        ReceiptTemplateType templateType,
        int copies)
    {
        if (!Enum.IsDefined(trigger))
        {
            throw new ArgumentException("سلوك الطباعة غير معروف.", nameof(trigger));
        }

        if (!Enum.IsDefined(templateType))
        {
            throw new ArgumentException("نوع القالب غير معروف.", nameof(templateType));
        }

        if (copies is < 1 or > MaxCopies)
        {
            throw new ArgumentException($"عدد النسخ يجب أن يكون بين 1 و {MaxCopies}.", nameof(copies));
        }

        return new PrintConfiguration(trigger, templateType, copies);
    }
}