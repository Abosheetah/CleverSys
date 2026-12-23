namespace CleverSys.Application.Common;

/// <summary>
/// مصدر السند. السندات اللي بتتسجل من تطبيق الموبايل بيتبقى في ملاحظاتها علامة،
/// وشاشات البرنامج بتستخدم العلامة دي عشان تبيّن إن الحركة جاية من الموبايل.
/// </summary>
public static class VoucherSource
{
    public const string MobileNoteTag = "من تطبيق الموبايل";

    public static bool IsFromMobile(string? notes) =>
        !string.IsNullOrWhiteSpace(notes) && notes.Contains(MobileNoteTag, StringComparison.Ordinal);

    /// <summary>
    /// بيضيف سطر «من تطبيق الموبايل (نظام · موديل)» لملاحظات المستخدم بدون ما يمسحها.
    /// </summary>
    public static string? BuildNotes(string? userNotes, string? deviceLabel)
    {
        string? note = null;
        if (!string.IsNullOrWhiteSpace(userNotes))
        {
            note = userNotes.Replace('\r', ' ').Trim();
            if (note.Length > 400)
            {
                note = note[..400];
            }
        }

        if (string.IsNullOrWhiteSpace(deviceLabel))
        {
            return note;
        }

        var tag = $"{MobileNoteTag} ({deviceLabel})";
        return note is null ? tag : $"{note}\n{tag}";
    }
}
