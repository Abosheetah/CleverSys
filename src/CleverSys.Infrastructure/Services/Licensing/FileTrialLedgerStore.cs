using System.Diagnostics;
using System.Text.Json;
using CleverSys.Application.Abstractions;

namespace CleverSys.Infrastructure.Services.Licensing;

/// <summary>
/// سجل التجربة في ملف داخل مجلد بيانات التطبيق (خارج قاعدة البيانات).
/// وجوده خارج القاعدة هو ما يمنع تجديد التجربة بحذف القاعدة أو استرجاع نسخة احتياطية قديمة.
/// الملف ليس سرّاً؛ الحماية الحقيقية أن الكود الموقّع مربوط بالجهاز، وأن الحاجز الزمني
/// يُؤخذ كأكبر قيمة بين القاعدة وهذا الملف، فلا يفيد العبث بواحد منهما وحده.
/// </summary>
public sealed class FileTrialLedgerStore : ITrialLedgerStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
    };

    private readonly string _path;

    public FileTrialLedgerStore()
        : this(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "CleverSys",
            "trial.state"))
    {
    }

    public FileTrialLedgerStore(string path)
    {
        _path = path;
    }

    public string FilePath => _path;

    public TrialLedger? Load()
    {
        try
        {
            if (!File.Exists(_path))
            {
                return null;
            }

            var json = File.ReadAllText(_path);
            return JsonSerializer.Deserialize<TrialLedger>(json, JsonOptions);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[CleverSys] تعذر قراءة سجل التجربة: {ex.Message}");
            return null;
        }
    }

    public void Save(TrialLedger ledger)
    {
        try
        {
            var directory = System.IO.Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(_path, JsonSerializer.Serialize(ledger, JsonOptions));
        }
        catch (Exception ex)
        {
            // فشل الكتابة لا يعطّل البرنامج: تبقى نسخة قاعدة البيانات كحاجز زمني.
            Debug.WriteLine($"[CleverSys] تعذر حفظ سجل التجربة: {ex.Message}");
        }
    }
}
