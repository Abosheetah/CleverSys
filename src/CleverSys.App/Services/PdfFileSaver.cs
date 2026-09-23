namespace CleverSys.App.Services;

/// <summary>
/// يحفظ ملفاً في مجلد بيانات التطبيق ثم يفتحه بعارض النظام.
/// </summary>
public interface IPdfFileSaver
{
    Task<string> SaveAsync(string fileName, byte[] content);

    Task OpenAsync(string path);
}

public sealed class PdfFileSaver : IPdfFileSaver
{
    public async Task<string> SaveAsync(string fileName, byte[] content)
    {
        var directory = FileSystem.AppDataDirectory;
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, fileName);
        await File.WriteAllBytesAsync(path, content);
        return path;
    }

    public Task OpenAsync(string path) =>
        Launcher.Default.OpenAsync(new OpenFileRequest("جرد الأصناف", new ReadOnlyFile(path)));
}