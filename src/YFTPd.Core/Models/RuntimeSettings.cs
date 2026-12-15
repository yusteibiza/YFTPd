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
/// Cuenta ya resuelta (contraseña descifrada) que se entrega a los servidores.
/// </summary>
public sealed record RuntimeUser(string Username, string Password, string RootFolder, bool ReadOnly);

/// <summary>
/// Valores ya resueltos (contraseña descifrada) que necesita el servidor para arrancar.
/// </summary>
public sealed record RuntimeSettings
{
    public required string RootFolder { get; init; }

    public required string Username { get; init; }

    public required string Password { get; init; }

    public bool ReadOnly { get; init; }

    public IReadOnlyList<RuntimeUser> Users { get; init; } = Array.Empty<RuntimeUser>();

    /// <summary>
    /// Usuarios efectivos. Los campos heredados permiten seguir usando el
    /// servidor desde pruebas o integraciones antiguas.
    /// </summary>
    public IReadOnlyList<RuntimeUser> EffectiveUsers => Users.Count > 0
        ? Users
        : new[] { new RuntimeUser(Username, Password, RootFolder, ReadOnly) };

    public string NetworkInterfaceId { get; init; } = string.Empty;

    public bool FtpEnabled { get; init; }

    public int FtpPort { get; init; }

    public int FtpPassivePortStart { get; init; }

    public int FtpPassivePortEnd { get; init; }

    public int FtpMaxConnections { get; init; }

    public string FtpPublicAddress { get; init; } = string.Empty;

    public bool SftpEnabled { get; init; }

    public int SftpPort { get; init; }

    public int SftpMaxConnections { get; init; }

    public int SftpIdleTimeoutSeconds { get; init; }

    public static RuntimeSettings FromSettings(AppSettings settings)
    {
        var users = settings.Users
            .Where(user => user.Enabled)
            .Select(user => new RuntimeUser(user.Username, user.Password, user.RootFolder, user.ReadOnly))
            .ToArray();

        if (users.Length == 0)
        {
            users = new[]
            {
                new RuntimeUser(settings.Username, settings.Password, settings.RootFolder, settings.ReadOnly),
            };
        }

        return new RuntimeSettings
        {
            RootFolder = users[0].RootFolder,
            Username = users[0].Username,
            Password = users[0].Password,
            ReadOnly = users[0].ReadOnly,
            Users = users,
            NetworkInterfaceId = settings.NetworkInterfaceId,
            FtpEnabled = settings.Ftp.Enabled,
            FtpPort = settings.Ftp.Port,
            FtpPassivePortStart = settings.Ftp.PassivePortStart,
            FtpPassivePortEnd = settings.Ftp.PassivePortEnd,
            FtpMaxConnections = settings.Ftp.MaxConnections,
            FtpPublicAddress = settings.Ftp.PublicAddress,
            SftpEnabled = settings.Sftp.Enabled,
            SftpPort = settings.Sftp.Port,
            SftpMaxConnections = settings.Sftp.MaxConnections,
            SftpIdleTimeoutSeconds = settings.Sftp.IdleTimeoutSeconds,
        };
    }
}
