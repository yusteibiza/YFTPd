using Microsoft.Extensions.Logging;
using YFTPd.Core.Services;

namespace YFTPd.Core.Servers;

public sealed class LogServiceLoggerProvider : ILoggerProvider
{
    private readonly LogService _log;

    public LogServiceLoggerProvider(LogService log)
    {
        _log = log;
    }

    public ILogger CreateLogger(string categoryName) => new ForwardingLogger(categoryName, _log);

    public void Dispose()
    {
    }

    private sealed class ForwardingLogger : ILogger
    {
        private readonly string _category;
        private readonly LogService _log;

        public ForwardingLogger(string category, LogService log)
        {
            _category = category;
            _log = log;
        }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Information;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel))
            {
                return;
            }

            // El ruido de infraestructura no aporta nada al usuario final.
            if (_category.StartsWith("Microsoft.", StringComparison.Ordinal) ||
                _category.StartsWith("System.", StringComparison.Ordinal))
            {
                return;
            }

            var message = formatter(state, exception);
            if (exception is not null)
            {
                message += " — " + exception.Message;
            }

            var shortCategory = _category.Split('.').LastOrDefault() ?? _category;
            var level = logLevel switch
            {
                LogLevel.Warning => Models.LogLevel.Warning,
                LogLevel.Error or LogLevel.Critical => Models.LogLevel.Error,
                LogLevel.Debug or LogLevel.Trace => Models.LogLevel.Debug,
                _ => Models.LogLevel.Info,
            };

            _log.Add(level, "FTP", $"[{shortCategory}] {message}");
        }
    }
}
