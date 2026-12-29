namespace CleverSys.Domain.Rules;

/// <summary>
/// قواعد الحدود المرجعية للسندات. الحدود دي **مش حدود منع**: السند بيتسجّل عادي،
/// وأي حد مرجعي بيتعدّى بيرجع رسالة تنبيه للمالك والمدير.
/// صفر أو أقل في أي حد معناه «الحد ده متفعّلش».
/// </summary>
public static class VoucherReferenceRules
{
    public static IReadOnlyList<string> Evaluate(
        decimal amount,
        string kindLabel,
        string voucherNumber,
        string username,
        decimal perVoucher,
        decimal perEmployeeDaily,
        decimal perBranchDaily,
        decimal employeeTotalToday,
        decimal branchTotalToday)
    {
        var messages = new List<string>();

        if (perVoucher > 0m && amount > perVoucher)
        {
            messages.Add(
                $"{kindLabel} {voucherNumber} بمبلغ {amount:N2} ج.م تعدّى الحد المرجعي للسند ({perVoucher:N2} ج.م).");
        }

        if (perEmployeeDaily > 0m && employeeTotalToday > perEmployeeDaily)
        {
            messages.Add(
                $"إجمالي سندات {username} النهارده {employeeTotalToday:N2} ج.م تعدّى الحد المرجعي اليومي للموظف ({perEmployeeDaily:N2} ج.م).");
        }

        if (perBranchDaily > 0m && branchTotalToday > perBranchDaily)
        {
            messages.Add(
                $"إجمالي سندات الفرع النهارده {branchTotalToday:N2} ج.م تعدّى الحد المرجعي اليومي للفرع ({perBranchDaily:N2} ج.م).");
        }

        return messages;
    }
}
