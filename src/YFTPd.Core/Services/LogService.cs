using System.Collections.Concurrent;

namespace YFTPd.Core.Services;

public sealed class LogService
{
    private const int MaxEntries = 3000;
    private readonly object _gate = new();
    private readonly List<Models.LogEntry> _entries = new();

    public event Action<Models.LogEntry>? EntryAdded;

    public IReadOnlyList<Models.LogEntry> Snapshot()
    {
        lock (_gate)
        {
            return _entries.ToArray();
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            _entries.Clear();
        }
    }

    public void Debug(string source, string message) => Add(Models.LogLevel.Debug, source, message);

    public void Info(string source, string message) => Add(Models.LogLevel.Info, source, message);

    public void Warn(string source, string message) => Add(Models.LogLevel.Warning, source, message);

    public void Error(string source, string message) => Add(Models.LogLevel.Error, source, message);

    public void Add(Models.LogLevel level, string source, string message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        var clean = message.Trim();
        if (clean.Length > 4000)
        {
            clean = clean[..4000] + "…";
        }

        var entry = new Models.LogEntry(DateTimeOffset.Now, level, source, clean);

        lock (_gate)
        {
            _entries.Add(entry);
            if (_entries.Count > MaxEntries)
            {
                _entries.RemoveRange(0, _entries.Count - MaxEntries);
            }
        }

        try
        {
            EntryAdded?.Invoke(entry);
        }
        catch
        {
            // Un suscriptor no debe tumbar el servidor.
        }
    }
}
