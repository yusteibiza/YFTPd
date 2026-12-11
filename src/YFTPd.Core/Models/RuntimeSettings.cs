namespace YFTPd.Core.Models;

public enum ServerProtocol
{
    Ftp,
    Sftp,
}

public sealed record ServerStatus(bool IsRunning, DateTimeOffset? StartedAt, string? Error)
{
    public static ServerStatus Stopped { get; } = new(false, null, null);
}

public sealed record ServerSnapshot(
    ServerStatus Ftp,
    ServerStatus Sftp,
    long FtpActiveConnections,
    long FtpTotalConnections,
    int SftpActiveConnections)
{
    public bool AnyRunning => Ftp.IsRunning || Sftp.IsRunning;
}

/// <summary>
/// Valores ya resueltos (contraseña descifrada) que necesita el servidor para arrancar.
/// </summary>
public sealed record RuntimeSettings
{
    public required string RootFolder { get; init; }

    public required string Username { get; init; }

    public required string Password { get; init; }

    public bool ReadOnly { get; init; }

    public bool FtpEnabled { get; init; }

    public int FtpPort { get; init; }

    public int FtpPassivePortStart { get; init; }

    public int FtpPassivePortEnd { get; init; }

    public int FtpMaxConnections { get; init; }

    public bool SftpEnabled { get; init; }

    public int SftpPort { get; init; }

    public int SftpMaxConnections { get; init; }

    public int SftpIdleTimeoutSeconds { get; init; }

    public static RuntimeSettings FromSettings(AppSettings settings)
    {
        return new RuntimeSettings
        {
            RootFolder = settings.RootFolder,
            Username = settings.Username,
            Password = settings.Password,
            ReadOnly = settings.ReadOnly,
            FtpEnabled = settings.Ftp.Enabled,
            FtpPort = settings.Ftp.Port,
            FtpPassivePortStart = settings.Ftp.PassivePortStart,
            FtpPassivePortEnd = settings.Ftp.PassivePortEnd,
            FtpMaxConnections = settings.Ftp.MaxConnections,
            SftpEnabled = settings.Sftp.Enabled,
            SftpPort = settings.Sftp.Port,
            SftpMaxConnections = settings.Sftp.MaxConnections,
            SftpIdleTimeoutSeconds = settings.Sftp.IdleTimeoutSeconds,
        };
    }
}
