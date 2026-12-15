using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Markup;
using YFTPd.App.Services;
using YFTPd.Core.Models;
using YFTPd.Core.Services;
using YFTPd.Core.Servers;
using YFTPd.Core.Validation;

namespace YFTPd.App;

public partial class App : Application
{
    private bool _shuttingDown;

    public App()
    {
        InitializeComponent();

        Logs = new LogService();
        Settings = new SettingsService(GetArgument("--data-dir="));
        Servers = new ServerManager(Logs, Settings.HostKeysDirectory);
        Theme = new ThemeManager(Settings);
        Localization = new LocalizationService(Settings);
        Localization.ApplyCulture();

        StartupDiagnostics.Log("Servicios inicializados");

        UnhandledException += (_, e) =>
        {
            Logs.Error("Aplicación", e.Exception.ToString());
            StartupDiagnostics.Log("Application.UnhandledException: " + e.Exception);
            LogXamlDetails(e.Exception);
        };

        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            StartupDiagnostics.Log("AppDomain.UnhandledException: " + e.ExceptionObject);
        };
    }

    public static App Instance => (App)Current;

    public SettingsService Settings { get; }

    public ServerManager Servers { get; }

    public LogService Logs { get; }

    public ThemeManager Theme { get; }

    public LocalizationService Localization { get; }

    public MainWindow? MainWindow { get; private set; }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        Theme.ApplyAccent(Theme.SystemIsDark, includeSystemAccent: true, includeColorResources: true);

        MainWindow = new MainWindow();
        MainWindow.Activate();

        var pageArgument = Environment.GetCommandLineArgs()
            .FirstOrDefault(argument => argument.StartsWith("--page=", StringComparison.OrdinalIgnoreCase));
        if (pageArgument is not null)
        {
            MainWindow.NavigateTo(pageArgument["--page=".Length..]);
        }

        if (!string.IsNullOrWhiteSpace(Settings.LastLoadWarning))
        {
            Logs.Warn("Ajustes", Settings.LastLoadWarning);
        }

        var rootOverride = GetArgument("--root=");
        if (!string.IsNullOrWhiteSpace(rootOverride))
        {
            var firstUser = Settings.Current.Users.FirstOrDefault();
            if (firstUser is not null)
            {
                firstUser.RootFolder = rootOverride;
            }

            Settings.Current.RootFolder = rootOverride;
            Settings.Save(Settings.Current);
        }

        Logs.Info("Aplicación", "YFTPd iniciado. Configuración: " + Settings.SettingsPath);

        if (Settings.Current.StartServersOnLaunch)
        {
            _ = StartServersOnLaunchAsync();
        }
    }

    internal async Task HandleWindowClosedAsync(Window closedWindow)
    {
        if (_shuttingDown || !ReferenceEquals(MainWindow, closedWindow))
        {
            return;
        }

        _shuttingDown = true;
        Logs.Info("Aplicación", "Cerrando YFTPd…");

        try
        {
            await Servers.DisposeAsync();
        }
        catch (Exception ex)
        {
            Logs.Warn("Aplicación", "Error al cerrar los servidores: " + ex.Message);
        }

        Exit();
    }

    public async Task RestartApplicationAsync()
    {
        var executable = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(executable))
        {
            return;
        }

        try
        {
            await Servers.DisposeAsync();

            var arguments = string.Join(" ", Environment.GetCommandLineArgs()
                .Skip(1)
                .Select(QuoteArgument));

            Process.Start(new ProcessStartInfo(executable)
            {
                UseShellExecute = false,
                WorkingDirectory = AppContext.BaseDirectory,
                Arguments = arguments,
            });
            Exit();
        }
        catch (Exception ex)
        {
            Logs.Error("Aplicación", "No se pudo reiniciar: " + ex.Message);
        }
    }

    private static string QuoteArgument(string argument)
    {
        return argument.Contains(' ') ? $"\"{argument.Replace("\"", "\\\"")}\"" : argument;
    }

    private async Task StartServersOnLaunchAsync()
    {
        try
        {
            var validation = SettingsValidator.Validate(Settings.Current);
            if (validation.HasErrors)
            {
                Logs.Warn("Inicio automático", "No se iniciaron los servidores: " + validation.ToDisplayText());
                return;
            }

            var runtime = RuntimeSettings.FromSettings(Settings.Current);
            await Servers.StartEnabledAsync(runtime);
        }
        catch (Exception ex)
        {
            Logs.Error("Inicio automático", ex.Message);
        }
    }

    private static string? GetArgument(string prefix)
    {
        return Environment.GetCommandLineArgs()
            .FirstOrDefault(argument => argument.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            ?[prefix.Length..];
    }

    private static void LogXamlDetails(Exception exception)
    {
        if (exception is XamlParseException xaml)
        {
            StartupDiagnostics.Log($"XAML parse: {xaml.Message}");
        }

        var inner = exception.InnerException;
        var depth = 0;
        while (inner is not null && depth < 5)
        {
            StartupDiagnostics.Log($"Inner[{depth}]: {inner.GetType().FullName}: {inner.Message}");
            inner = inner.InnerException;
            depth++;
        }
    }
}
