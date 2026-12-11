using System.Text.Json;
using YFTPd.Core.Models;

namespace YFTPd.Core.Services;

public sealed class SettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
    };

    private readonly object _gate = new();
    private readonly string _settingsPath;

    public SettingsService(string? dataDirectory = null)
    {
        DataDirectory = dataDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "YFTPd");

        Directory.CreateDirectory(DataDirectory);
        _settingsPath = Path.Combine(DataDirectory, "settings.json");
        Current = LoadOrCreate();
    }

    public string DataDirectory { get; }

    public string SettingsPath => _settingsPath;

    public string HostKeysDirectory => Path.Combine(DataDirectory, "hostkeys");

    public AppSettings Current { get; private set; }

    public string? LastLoadWarning { get; private set; }

    public event Action? Changed;

    public void Save(AppSettings settings)
    {
        lock (_gate)
        {
            settings.Normalize();
            settings.PasswordProtected = SecretProtector.Protect(settings.Password);

            Directory.CreateDirectory(DataDirectory);

            // Crear la carpeta raíz es opcional: si no se puede acceder a ella,
            // la configuración de apariencia debe guardarse igualmente.
            try
            {
                Directory.CreateDirectory(settings.RootFolder);
            }
            catch
            {
                // La validación de la carpeta raíz se hace al iniciar los servidores.
            }

            var tempPath = _settingsPath + ".tmp";
            var json = JsonSerializer.Serialize(settings, JsonOptions);
            File.WriteAllText(tempPath, json);

            // Reemplazo atómico para no dejar una configuración a medias.
            try
            {
                File.Move(tempPath, _settingsPath, overwrite: true);
            }
            catch (IOException)
            {
                File.Copy(tempPath, _settingsPath, overwrite: true);
                File.Delete(tempPath);
            }

            Current = settings;
        }

        Changed?.Invoke();
    }

    public void Reload()
    {
        lock (_gate)
        {
            Current = LoadOrCreate();
        }

        Changed?.Invoke();
    }

    private AppSettings LoadOrCreate()
    {
        AppSettings settings;
        LastLoadWarning = null;

        if (!File.Exists(_settingsPath))
        {
            settings = new AppSettings();
            EnsurePassword(settings);
            SaveInitial(settings);
            return settings;
        }

        try
        {
            var json = File.ReadAllText(_settingsPath);
            settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            LastLoadWarning = "No se pudo leer la configuración. Se creó una nueva.";
            TryBackupBrokenSettings();
            settings = new AppSettings();
            EnsurePassword(settings);
            SaveInitial(settings);
            return settings;
        }

        settings.Normalize();

        if (SecretProtector.TryUnprotect(settings.PasswordProtected, out var password))
        {
            settings.Password = password;
        }
        else
        {
            LastLoadWarning = "No se pudo descifrar la contraseña guardada. Se generó una nueva.";
            EnsurePassword(settings);
            SaveInitial(settings);
            return settings;
        }

        if (string.IsNullOrEmpty(settings.Password))
        {
            EnsurePassword(settings);
            SaveInitial(settings);
        }

        try
        {
            Directory.CreateDirectory(settings.RootFolder);
        }
        catch
        {
            // La validación de la UI mostrará el problema; no impedimos abrir la app.
        }

        return settings;
    }

    private static void EnsurePassword(AppSettings settings)
    {
        if (string.IsNullOrEmpty(settings.Password))
        {
            settings.Password = PasswordGenerator.Create();
        }
    }

    private void SaveInitial(AppSettings settings)
    {
        settings.Normalize();
        settings.PasswordProtected = SecretProtector.Protect(settings.Password);
        Directory.CreateDirectory(DataDirectory);

        try
        {
            Directory.CreateDirectory(settings.RootFolder);
        }
        catch
        {
            // Se valida más adelante.
        }

        File.WriteAllText(_settingsPath, JsonSerializer.Serialize(settings, JsonOptions));
        Current = settings;
    }

    private void TryBackupBrokenSettings()
    {
        try
        {
            var backup = Path.Combine(DataDirectory, $"settings.broken-{DateTime.Now:yyyyMMdd-HHmmss}.json");
            File.Move(_settingsPath, backup, overwrite: true);
        }
        catch
        {
            // Sin copia de seguridad, pero la app puede continuar.
        }
    }
}

internal static class SettingsExtensions
{
    public static void Normalize(this AppSettings settings)
    {
        settings.RootFolder = string.IsNullOrWhiteSpace(settings.RootFolder)
            ? AppSettings.DefaultRootFolder
            : settings.RootFolder.Trim();

        settings.Username = (settings.Username ?? string.Empty).Trim();
        settings.Ftp ??= new FtpSettings();
        settings.Sftp ??= new SftpSettings();
        settings.Appearance ??= new AppearanceSettings();

        settings.Appearance.Theme = settings.Appearance.Theme is "Light" or "Dark" ? settings.Appearance.Theme : "System";
        settings.Appearance.Accent = string.IsNullOrWhiteSpace(settings.Appearance.Accent) ? "Blue" : settings.Appearance.Accent;
        settings.Appearance.Language = settings.Appearance.Language is "es" or "en" or "ca" or "fr" or "it" or "pt"
            ? settings.Appearance.Language
            : "es";
    }
}
