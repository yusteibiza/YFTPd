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
    private readonly string _fallbackSettingsPath;
    private string _activeSettingsPath;

    public SettingsService(string? dataDirectory = null)
    {
        DataDirectory = dataDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "YFTPd");

        Directory.CreateDirectory(DataDirectory);
        _settingsPath = Path.Combine(DataDirectory, "settings.json");

        // Si la carpeta de datos no permite escribir (por permisos o una política
        // del equipo), se usa una copia junto al ejecutable, que es de este usuario.
        _fallbackSettingsPath = Path.Combine(AppContext.BaseDirectory, "settings.fallback.json");
        _activeSettingsPath = _settingsPath;
        Current = LoadOrCreate();
    }

    public string DataDirectory { get; }

    public string SettingsPath => _activeSettingsPath;

    public string HostKeysDirectory => Path.Combine(DataDirectory, "hostkeys");

    public AppSettings Current { get; private set; }

    public string? LastLoadWarning { get; private set; }

    public string? LastSaveWarning { get; private set; }

    public event Action? Changed;

    public void Save(AppSettings settings)
    {
        lock (_gate)
        {
            settings.Normalize();
            ProtectPasswords(settings);

            foreach (var root in settings.Users.Where(user => user.Enabled).Select(user => user.RootFolder))
            {
                try
                {
                    Directory.CreateDirectory(root);
                }
                catch
                {
                    // La validación de la carpeta raíz se hace al iniciar los servidores.
                }
            }

            var json = JsonSerializer.Serialize(settings, JsonOptions);
            LastSaveWarning = null;

            try
            {
                PersistSettingsJson(json, _settingsPath);
                _activeSettingsPath = _settingsPath;
                TryDelete(_fallbackSettingsPath);
            }
            catch (Exception primaryError) when (primaryError is IOException or UnauthorizedAccessException)
            {
                // La ubicación principal puede estar bloqueada por una política
                // del equipo. Guardamos junto al ejecutable para no perder el cambio.
                try
                {
                    PersistSettingsJson(json, _fallbackSettingsPath);
                    _activeSettingsPath = _fallbackSettingsPath;
                    LastSaveWarning = "No se pudo escribir en la carpeta de datos; se guardó una copia junto al ejecutable.";
                }
                catch
                {
                    throw new InvalidOperationException(
                        "No se pudo guardar la configuración en la carpeta de datos ni en la carpeta de la aplicación.",
                        primaryError);
                }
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
        LastLoadWarning = null;

        var primaryExists = File.Exists(_settingsPath);
        var fallbackExists = File.Exists(_fallbackSettingsPath);

        string? source = null;
        if (primaryExists && fallbackExists)
        {
            source = File.GetLastWriteTimeUtc(_fallbackSettingsPath) > File.GetLastWriteTimeUtc(_settingsPath)
                ? _fallbackSettingsPath
                : _settingsPath;
        }
        else if (primaryExists)
        {
            source = _settingsPath;
        }
        else if (fallbackExists)
        {
            source = _fallbackSettingsPath;
        }

        if (source is null)
        {
            var fresh = new AppSettings();
            EnsurePassword(fresh);
            SaveInitial(fresh);
            return fresh;
        }

        if (!TryLoadFrom(source, out var settings) || settings is null)
        {
            var other = string.Equals(source, _settingsPath, StringComparison.OrdinalIgnoreCase)
                ? _fallbackSettingsPath
                : _settingsPath;

            if (File.Exists(other) && TryLoadFrom(other, out settings) && settings is not null)
            {
                source = other;
                LastLoadWarning = "Se está usando la copia de seguridad de la configuración.";
            }
            else
            {
                LastLoadWarning = "No se pudo leer la configuración. Se creó una nueva.";
                TryBackupBrokenSettings();
                settings = new AppSettings();
                EnsurePassword(settings);
                SaveInitial(settings);
                return settings;
            }
        }

        _activeSettingsPath = source;
        settings.Normalize();

        var passwordChanged = false;
        foreach (var user in settings.Users)
        {
            if (SecretProtector.TryUnprotect(user.PasswordProtected, out var password) &&
                !string.IsNullOrEmpty(password))
            {
                user.Password = password;
            }
            else
            {
                user.Password = PasswordGenerator.Create();
                passwordChanged = true;
            }
        }

        if (passwordChanged)
        {
            LastLoadWarning = "No se pudo descifrar alguna contraseña guardada. Se generó una nueva para ese usuario.";
            SaveInitial(settings);
            return settings;
        }

        // Mantener el campo heredado en memoria para las integraciones antiguas.
        settings.Password = settings.Users[0].Password;
        settings.PasswordProtected = settings.Users[0].PasswordProtected;

        foreach (var root in settings.Users.Where(user => user.Enabled).Select(user => user.RootFolder))
        {
            try
            {
                Directory.CreateDirectory(root);
            }
            catch
            {
                // La validación de la UI mostrará el problema; no impedimos abrir la app.
            }
        }

        return settings;
    }

    private static bool TryLoadFrom(string path, out AppSettings? settings)
    {
        try
        {
            var json = File.ReadAllText(path);
            settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
            return settings is not null;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            settings = null;
            return false;
        }
    }

    private static void EnsurePassword(AppSettings settings)
    {
        settings.Normalize();
        foreach (var user in settings.Users)
        {
            if (string.IsNullOrEmpty(user.Password))
            {
                user.Password = PasswordGenerator.Create();
            }
        }
    }

    private static void ProtectPasswords(AppSettings settings)
    {
        foreach (var user in settings.Users)
        {
            user.PasswordProtected = SecretProtector.Protect(user.Password);
        }

        // La versión antigua lee la primera cuenta desde los campos heredados.
        var primary = settings.Users[0];
        settings.Username = primary.Username;
        settings.RootFolder = primary.RootFolder;
        settings.ReadOnly = primary.ReadOnly;
        settings.Password = primary.Password;
        settings.PasswordProtected = primary.PasswordProtected;
    }

    private void SaveInitial(AppSettings settings)
    {
        settings.Normalize();
        ProtectPasswords(settings);

        foreach (var root in settings.Users.Where(user => user.Enabled).Select(user => user.RootFolder))
        {
            try
            {
                Directory.CreateDirectory(root);
            }
            catch
            {
                // Se valida más adelante.
            }
        }

        var json = JsonSerializer.Serialize(settings, JsonOptions);
        try
        {
            PersistSettingsJson(json, _settingsPath);
            _activeSettingsPath = _settingsPath;
        }
        catch (Exception primaryError) when (primaryError is IOException or UnauthorizedAccessException)
        {
            PersistSettingsJson(json, _fallbackSettingsPath);
            _activeSettingsPath = _fallbackSettingsPath;
            LastLoadWarning = "La carpeta de datos no permite escribir; se usa la copia junto al ejecutable.";
        }

        Current = settings;
    }

    /// <summary>
    /// Guarda el JSON con un temporal único. Si el temporal no se puede crear
    /// (por un archivo bloqueado o una política del equipo), escribe directamente
    /// el archivo final para no perder el cambio del usuario.
    /// </summary>
    private static void PersistSettingsJson(string json, string targetPath)
    {
        var directory = Path.GetDirectoryName(targetPath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var tempPath = targetPath + "." + Guid.NewGuid().ToString("N") + ".tmp";

        try
        {
            File.WriteAllText(tempPath, json);
            try
            {
                File.Move(tempPath, targetPath, overwrite: true);
            }
            catch (IOException)
            {
                File.Copy(tempPath, targetPath, overwrite: true);
                TryDelete(tempPath);
            }

            return;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            TryDelete(tempPath);
        }

        // Último recurso: escribir el archivo definitivo. Es preferible guardar
        // la configuración a dejar al usuario sin poder crear usuarios.
        File.WriteAllText(targetPath, json);
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Un temporal bloqueado no debe impedir el guardado.
        }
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
        settings.Users ??= new List<UserAccountSettings>();

        // Migración desde la versión de una sola cuenta.
        if (settings.Users.Count == 0)
        {
            settings.Users.Add(new UserAccountSettings
            {
                Username = settings.Username,
                Password = settings.Password,
                PasswordProtected = settings.PasswordProtected,
                RootFolder = settings.RootFolder,
                ReadOnly = settings.ReadOnly,
                Enabled = true,
            });
        }

        foreach (var user in settings.Users)
        {
            user.Id = string.IsNullOrWhiteSpace(user.Id) ? Guid.NewGuid().ToString("N") : user.Id;
            user.Username = (user.Username ?? string.Empty).Trim();
            user.RootFolder = string.IsNullOrWhiteSpace(user.RootFolder)
                ? AppSettings.DefaultRootFolder
                : user.RootFolder.Trim();
        }

        if (settings.Users.All(user => !user.Enabled))
        {
            settings.Users[0].Enabled = true;
        }

        // Mantener los campos heredados sincronizados con la primera cuenta.
        var primary = settings.Users[0];
        settings.Username = primary.Username;
        settings.RootFolder = primary.RootFolder;
        settings.ReadOnly = primary.ReadOnly;
        settings.Password = primary.Password;
        settings.PasswordProtected = primary.PasswordProtected;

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
