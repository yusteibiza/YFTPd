using System.Text.Json.Serialization;

namespace YFTPd.Core.Models;

/// <summary>
/// Configuración persistente de la aplicación. La contraseña nunca se guarda en claro:
/// se guarda protegida con DPAPI en <see cref="PasswordProtected"/>.
/// </summary>
public sealed class AppSettings
{
    public int SchemaVersion { get; set; } = 1;

    public string RootFolder { get; set; } = DefaultRootFolder;

    public string Username { get; set; } = "yftpd";

    public string PasswordProtected { get; set; } = string.Empty;

    /// <summary>Contraseña en claro solo en memoria. No se serializa.</summary>
    [JsonIgnore]
    public string Password { get; set; } = string.Empty;

    public bool ReadOnly { get; set; }

    public bool StartServersOnLaunch { get; set; }

    public FtpSettings Ftp { get; set; } = new();

    public SftpSettings Sftp { get; set; } = new();

    public AppearanceSettings Appearance { get; set; } = new();

    public static string DefaultRootFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "YFTPd");

    public AppSettings Clone()
    {
        return new AppSettings
        {
            SchemaVersion = SchemaVersion,
            RootFolder = RootFolder,
            Username = Username,
            PasswordProtected = PasswordProtected,
            Password = Password,
            ReadOnly = ReadOnly,
            StartServersOnLaunch = StartServersOnLaunch,
            Ftp = Ftp.Clone(),
            Sftp = Sftp.Clone(),
            Appearance = Appearance.Clone(),
        };
    }
}

public sealed class FtpSettings
{
    public bool Enabled { get; set; } = true;

    public int Port { get; set; } = 2121;

    public int PassivePortStart { get; set; } = 50000;

    public int PassivePortEnd { get; set; } = 50100;

    public int MaxConnections { get; set; } = 20;

    public FtpSettings Clone() => (FtpSettings)MemberwiseClone();
}

public sealed class SftpSettings
{
    public bool Enabled { get; set; } = true;

    public int Port { get; set; } = 2222;

    public int MaxConnections { get; set; } = 20;

    public int IdleTimeoutSeconds { get; set; } = 300;

    public SftpSettings Clone() => (SftpSettings)MemberwiseClone();
}

public sealed class AppearanceSettings
{
    /// <summary>System, Light o Dark.</summary>
    public string Theme { get; set; } = "System";

    /// <summary>Clave del color de énfasis (Blue, Teal, Green, Purple, Pink, Orange, Red, Slate).</summary>
    public string Accent { get; set; } = "Blue";

    /// <summary>es, en, ca, fr, it o pt.</summary>
    public string Language { get; set; } = "es";

    public AppearanceSettings Clone() => (AppearanceSettings)MemberwiseClone();
}
