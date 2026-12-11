using System.Text;
using YFTPd.Core.Services;

namespace YFTPd.Core.Servers;

/// <summary>
/// SFTPServerLib escribe su registro en Console. Este writer lo convierte en entradas
/// para la página de registro sin bloquear los hilos del servidor.
/// </summary>
public sealed class SftpConsoleWriter : TextWriter
{
    private readonly LogService _log;
    private readonly StringBuilder _buffer = new();
    private readonly object _gate = new();

    public SftpConsoleWriter(LogService log)
    {
        _log = log;
    }

    public override Encoding Encoding => Encoding.UTF8;

    public override void Write(char value)
    {
        lock (_gate)
        {
            if (value == '\r')
            {
                return;
            }

            if (value == '\n')
            {
                FlushLineLocked();
                return;
            }

            _buffer.Append(value);
            if (_buffer.Length > 8000)
            {
                FlushLineLocked();
            }
        }
    }

    public override void Write(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return;
        }

        foreach (var c in value)
        {
            Write(c);
        }
    }

    public override void WriteLine(string? value)
    {
        if (value is not null)
        {
            Write(value);
        }

        Write('\n');
    }

    public override void Flush()
    {
        lock (_gate)
        {
            FlushLineLocked();
        }
    }

    private void FlushLineLocked()
    {
        if (_buffer.Length == 0)
        {
            return;
        }

        var line = _buffer.ToString().Trim();
        _buffer.Clear();

        if (string.IsNullOrWhiteSpace(line) || IsDecoration(line) || IsNoise(line))
        {
            return;
        }

        var level = line.Contains('✗') || line.Contains("Error", StringComparison.OrdinalIgnoreCase) ||
                    line.Contains("failed", StringComparison.OrdinalIgnoreCase)
            ? Models.LogLevel.Warning
            : Models.LogLevel.Info;

        _log.Add(level, "SFTP", line);
    }

    private static bool IsDecoration(string line)
    {
        // Marcos y separadores del banner de la librería.
        return line.StartsWith('╔') || line.StartsWith('║') || line.StartsWith('╚') ||
               line.All(c => c is '═' or '─' or '-' or '=' or ' ' or '╔' or '╗' or '╚' or '╝' or '║');
    }

    private static bool IsNoise(string line)
    {
        // La propia librería imprime la configuración y la traza de una conexión
        // de comprobación que abre YFTPd al arrancar. No aporta nada al usuario.
        if (line.StartsWith("[STACKTRACE]", StringComparison.Ordinal) ||
            line.StartsWith("at ", StringComparison.Ordinal) ||
            line.StartsWith("--- End of stack trace", StringComparison.Ordinal) ||
            line.StartsWith("[ERROR in AcceptSocket]", StringComparison.Ordinal))
        {
            return true;
        }

        return line.StartsWith("Listen Address:", StringComparison.Ordinal) ||
               line.StartsWith("Port:", StringComparison.Ordinal) ||
               line.StartsWith("Root Directory:", StringComparison.Ordinal) ||
               line.StartsWith("Max Connections:", StringComparison.Ordinal) ||
               line.StartsWith("Users:", StringComparison.Ordinal) ||
               line.StartsWith("Listening on", StringComparison.Ordinal) ||
               line.StartsWith("Waiting for SFTP client", StringComparison.Ordinal) ||
               line.StartsWith("SFTP Server stopped", StringComparison.Ordinal);
    }
}
