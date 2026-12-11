namespace YFTPd.App.Helpers;

public static class Formatting
{
    public static string Bytes(long bytes)
    {
        if (bytes < 1024)
        {
            return $"{bytes} B";
        }

        string[] units = { "KB", "MB", "GB", "TB" };
        var value = (double)bytes;
        var unit = -1;
        do
        {
            value /= 1024;
            unit++;
        }
        while (value >= 1024 && unit < units.Length - 1);

        return $"{value:0.#} {units[unit]}";
    }

    public static string Uptime(DateTimeOffset? startedAt)
    {
        if (startedAt is null)
        {
            return string.Empty;
        }

        var elapsed = DateTimeOffset.Now - startedAt.Value;
        if (elapsed.TotalDays >= 1)
        {
            return $"{(int)elapsed.TotalDays} d {elapsed.Hours} h";
        }

        if (elapsed.TotalHours >= 1)
        {
            return $"{(int)elapsed.TotalHours} h {elapsed.Minutes} min";
        }

        return $"{Math.Max(1, (int)elapsed.TotalMinutes)} min";
    }

    public static string StartedAt(DateTimeOffset? startedAt)
    {
        return startedAt is null ? "—" : startedAt.Value.ToLocalTime().ToString("HH:mm");
    }
}
