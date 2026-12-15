using System.Text.Json.Serialization;

namespace YFTPd.Core.Models;

/// <summary>
/// Configuración persistente de la aplicación. La contraseña nunca se guarda en claro:
/// se guarda protegida con DPAPI en <see cref="PasswordProtected"/>.
/// </summary>
public sealed class AppSettings
{
    public int SchemaVersion { get; set; } = 2;

    /// <summary>Campos heredados de la versión de una sola cuenta; se migran a <see cref="Users"/>.</summary>
    public string RootFolder { get; set; } = DefaultRootFolder;

    public string Username { get; set; } = "yftpd";

    public string PasswordProtected { get; set; } = string.Empty;

    /// <summary>Contraseña en claro solo en memoria. No se serializa.</summary>
    [JsonIgnore]
    public string Password { get; set; } = string.Empty;

    public bool ReadOnly { get; set; }

    public List<UserAccountSettings> Users { get; set; } = new();

    public bool StartServersOnLaunch { get; set; }

    public bool MinimizeToTray { get; set; }

    public bool CloseToTray { get; set; }

    /// <summary>Id de la tarjeta de red preferida; vacío = automática.</summary>
    public string NetworkInterfaceId { get; set; } = string.Empty;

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
            Users = Users.Select(user => user.Clone()).ToList(),
            StartServersOnLaunch = StartServersOnLaunch,
            MinimizeToTray = MinimizeToTray,
            CloseToTray = CloseToTray,
            NetworkInterfaceId = NetworkInterfaceId,
            Ftp = Ftp.Clone(),
            Sftp = Sftp.Clone(),
            Appearance = Appearance.Clone(),
        };
    }
}

/// <summary>
/// Cuenta independiente. Cada usuario tiene su propia contraseña, carpeta raíz
/// y permiso de solo lectura.
/// </summary>
public sealed class UserAccountSettings
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    public string Username { get; set; } = "yftpd";

    public string PasswordProtected { get; set; } = string.Empty;

    [JsonIgnore]
    public string Password { get; set; } = string.Empty;

    public string RootFolder { get; set; } = AppSettings.DefaultRootFolder;

    public bool ReadOnly { get; set; }

    public bool Enabled { get; set; } = true;

    [JsonIgnore]
    public string AccessLabel => ReadOnly ? "Solo lectura" : "Lectura y escritura";

    [JsonIgnore]
    public string EnabledLabel => Enabled ? "Activo" : "Desactivado";

    public UserAccountSettings Clone()
    {
        return new UserAccountSettings
        {
            Id = Id,
            Username = Username,
            PasswordProtected = PasswordProtected,
            Password = Password,
            RootFolder = RootFolder,
            ReadOnly = ReadOnly,
            Enabled = Enabled,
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

    /// <summary>IP o nombre público que se anuncia en PASV a clientes de fuera; vacío = IP local.</summary>
    public string PublicAddress { get; set; } = string.Empty;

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
