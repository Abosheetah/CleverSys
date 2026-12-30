using CleverSys.Api.Hosting;

namespace CleverSys.Api.Tests;

/// <summary>
/// إعدادات خدمة الموبايل: التحقق من المنفذ، والحفظ والقراءة، وإن الملف التالف أو المنفذ
/// الغلط مينفعش يوقف الشاشة.
/// </summary>
public sealed class MobileServiceSettingsTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "cleversys-service-tests", Guid.NewGuid().ToString("N"));

    public MobileServiceSettingsTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try
        {
            Directory.Delete(_dir, recursive: true);
        }
        catch (IOException)
        {
            // ملف مقفول من عملية الاختبار نفسها.
        }
    }

    private string FilePath => Path.Combine(_dir, "mobile-service.json");

    [Theory]
    [InlineData("5080", 5080)]
    [InlineData(" 6000 ", 6000)]
    [InlineData("1024", 1024)]
    [InlineData("65535", 65535)]
    public void Accepts_valid_ports(string text, int expected)
    {
        Assert.True(MobileServiceSettings.TryParsePort(text, out var port, out var error));
        Assert.Null(error);
        Assert.Equal(expected, port);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc")]
    [InlineData("50")]
    [InlineData("70000")]
    [InlineData("-1")]
    public void Rejects_invalid_ports_with_an_arabic_message(string text)
    {
        Assert.False(MobileServiceSettings.TryParsePort(text, out _, out var error));
        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    [Fact]
    public void Defaults_are_5080_and_no_autostart()
    {
        var settings = new MobileServiceSettingsStore(FilePath).Load();

        Assert.Equal(5080, settings.Port);
        Assert.False(settings.StartWithWindows);
    }

    [Fact]
    public void Saves_and_loads_again()
    {
        var store = new MobileServiceSettingsStore(FilePath);
        store.Save(new MobileServiceSettings { Port = 6001, StartWithWindows = true });

        var loaded = store.Load();

        Assert.Equal(6001, loaded.Port);
        Assert.True(loaded.StartWithWindows);
    }

    [Fact]
    public void Corrupt_file_falls_back_to_defaults()
    {
        File.WriteAllText(FilePath, "{ ده مش JSON");

        var loaded = new MobileServiceSettingsStore(FilePath).Load();

        Assert.Equal(5080, loaded.Port);
    }

    [Fact]
    public void Out_of_range_port_in_the_file_falls_back_to_default()
    {
        File.WriteAllText(FilePath, "{\"Port\": 99999, \"StartWithWindows\": true}");

        var loaded = new MobileServiceSettingsStore(FilePath).Load();

        Assert.Equal(5080, loaded.Port);
        Assert.True(loaded.StartWithWindows);
    }
}
