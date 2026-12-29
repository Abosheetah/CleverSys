using System.Text.Json;

namespace CleverSys.Api.Security;

/// <summary>نتيجة سند اترحّل — محفوظة بمفتاح منع التكرار.</summary>
public sealed record IdempotencyRecord(
    string Kind,
    Guid VoucherId,
    string Number,
    decimal Amount,
    DateTime CreatedAtUtc,
    string? CreatedBy = null,
    string? Device = null);

/// <summary>
/// منع تكرار السندات: نفس المفتاح بيرجّع نفس النتيجة بدل ما يعمل سند تاني.
/// التخزين في ملف JSON جانب الخدمة (مفيش تغيير في قاعدة البيانات ولا هجرة)،
/// والكتابة بتبقى ذرية (ملف مؤقت ثم استبدال) عشان الملف ميبوظش لو الجهاز قفل في النص.
/// </summary>
public sealed class IdempotencyStore
{
    private static readonly TimeSpan Retention = TimeSpan.FromDays(60);

    private readonly string _path;
    private readonly ILogger<IdempotencyStore> _logger;
    private readonly Dictionary<string, IdempotencyRecord> _records = new(StringComparer.Ordinal);
    private readonly object _gate = new();

    public IdempotencyStore(IConfiguration configuration, IHostEnvironment environment, ILogger<IdempotencyStore> logger)
    {
        _logger = logger;

        var path = configuration["CleverSysApi:IdempotencyFile"];
        if (string.IsNullOrWhiteSpace(path))
        {
            path = "api-idempotency.json";
        }

        if (!Path.IsPathRooted(path))
        {
            path = Path.Combine(environment.ContentRootPath, path);
        }

        _path = path;
        Load();
    }

    public bool TryGet(string key, out IdempotencyRecord record)
    {
        lock (_gate)
        {
            return _records.TryGetValue(key, out record!);
        }
    }

    public void Save(string key, IdempotencyRecord record)
    {
        lock (_gate)
        {
            _records[key] = record;
            Persist();
        }
    }

    private void Load()
    {
        try
        {
            if (!File.Exists(_path))
            {
                return;
            }

            var json = File.ReadAllText(_path);
            var loaded = JsonSerializer.Deserialize<Dictionary<string, IdempotencyRecord>>(json);
            if (loaded is null)
            {
                return;
            }

            var cutoff = DateTime.UtcNow - Retention;
            foreach (var pair in loaded)
            {
                if (pair.Value.CreatedAtUtc >= cutoff)
                {
                    _records[pair.Key] = pair.Value;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "idempotency-load-failed");
        }
    }

    private void Persist()
    {
        try
        {
            var json = JsonSerializer.Serialize(_records);
            var temp = _path + ".tmp";
            File.WriteAllText(temp, json);
            File.Move(temp, _path, overwrite: true);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "idempotency-persist-failed");
        }
    }
}
