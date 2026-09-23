namespace CleverSys.App.Services.Diagnostics;

public static class AppLog
{
    private static readonly object Gate = new();

    public static void Write(string source, Exception exception)
    {
        try
        {
            var path = Path.Combine(Path.GetTempPath(), "cleverapp.err.log");
            var line =
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [{source}] {exception.GetType().FullName}: {exception.Message}\n{exception.StackTrace}\n";
            lock (Gate)
            {
                File.AppendAllText(path, line);
            }
        }
        catch
        {
        }
    }
}