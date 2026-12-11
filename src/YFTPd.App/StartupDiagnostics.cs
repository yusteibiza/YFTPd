namespace YFTPd.App;

internal static class StartupDiagnostics
{
    private static readonly object Gate = new();

    public static string LogPath => Path.Combine(AppContext.BaseDirectory, "startup.log");

    public static void Log(string message)
    {
        try
        {
            lock (Gate)
            {
                var directory = Path.GetDirectoryName(LogPath);
                if (!string.IsNullOrWhiteSpace(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                File.AppendAllText(LogPath, $"{DateTime.Now:HH:mm:ss.fff} {message}{Environment.NewLine}");
            }
        }
        catch
        {
            // Diagnóstico best-effort.
        }
    }
}
