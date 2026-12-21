namespace CleverSys.Application.Abstractions;

/// <summary>
/// سجل التجربة خارج قاعدة البيانات — نسخة ثانية من بداية التجربة وآخر وقت شوهد فيه البرنامج.
/// وجوده خارج القاعدة يمنع إعادة التجربة بحذف القاعدة أو استرجاع نسخة احتياطية قديمة،
/// ويجعل إرجاع ساعة الجهاز للخلف قابلاً للكشف.
/// </summary>
/// <param name="DeviceId">الجهاز الذي كُتب له السجل.</param>
/// <param name="TrialSerial">رقم الترخيص التجريبي الذي يخصّه تاريخ البداية (فارغ لو لا تجربة بعد).</param>
/// <param name="FirstSeenUtc">أول مرة ظهرت فيها هذه التجربة على هذا الجهاز (UTC).</param>
/// <param name="LastSeenUtc">آخر وقت شوهد فيه البرنامج يعمل (UTC).</param>
/// <param name="ClockRollbackCount">عدد مرات اكتشاف رجوع الساعة للخلف.</param>
public sealed record TrialLedger(
    string DeviceId,
    string? TrialSerial,
    DateTime FirstSeenUtc,
    DateTime LastSeenUtc,
    int ClockRollbackCount);

/// <summary>قراءة وكتابة سجل التجربة.</summary>
public interface ITrialLedgerStore
{
    /// <summary>يقرأ السجل، أو null لو لم يوجد أو كان تالفاً.</summary>
    TrialLedger? Load();

    void Save(TrialLedger ledger);
}
