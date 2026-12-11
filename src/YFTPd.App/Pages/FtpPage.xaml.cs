using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using YFTPd.App.Helpers;
using YFTPd.Core.Models;
using YFTPd.Core.Validation;

namespace YFTPd.App.Pages;

public sealed partial class FtpPage : Page
{
    private bool _busy;

    public FtpPage()
    {
        InitializeComponent();
    }

    protected override void OnNavigatedTo(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        App.Instance.Servers.StatusChanged += OnServerStatusChanged;
        LoadFromSettings();
        RefreshStatus();
    }

    protected override void OnNavigatedFrom(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        App.Instance.Servers.StatusChanged -= OnServerStatusChanged;
        base.OnNavigatedFrom(e);
    }

    private void LoadFromSettings()
    {
        var settings = App.Instance.Settings.Current;
        EnabledToggle.IsOn = settings.Ftp.Enabled;
        PortBox.Value = settings.Ftp.Port;
        PassiveStartBox.Value = settings.Ftp.PassivePortStart;
        PassiveEndBox.Value = settings.Ftp.PassivePortEnd;
        MaxConnectionsBox.Value = settings.Ftp.MaxConnections;
        RootFolderBox.Text = settings.RootFolder;
        ReadOnlyToggle.IsOn = settings.ReadOnly;
    }

    private bool ReadControls()
    {
        var settings = App.Instance.Settings.Current;
        settings.Ftp.Enabled = EnabledToggle.IsOn;
        settings.Ftp.Port = ReadInt(PortBox, settings.Ftp.Port);
        settings.Ftp.PassivePortStart = ReadInt(PassiveStartBox, settings.Ftp.PassivePortStart);
        settings.Ftp.PassivePortEnd = ReadInt(PassiveEndBox, settings.Ftp.PassivePortEnd);
        settings.Ftp.MaxConnections = ReadInt(MaxConnectionsBox, settings.Ftp.MaxConnections);
        settings.RootFolder = RootFolderBox.Text.Trim();
        settings.ReadOnly = ReadOnlyToggle.IsOn;
        return true;
    }

    private async void OnSaveClick(object sender, RoutedEventArgs e)
    {
        if (_busy)
        {
            return;
        }

        ReadControls();
        var settings = App.Instance.Settings.Current;
        var validation = WithoutSftpIssues(SettingsValidator.Validate(settings));

        if (validation.HasErrors)
        {
            ShowBar(InfoBarSeverity.Error, "Revisa la configuración", validation.ToDisplayText());
            return;
        }

        try
        {
            Directory.CreateDirectory(settings.RootFolder);
        }
        catch (Exception ex)
        {
            ShowBar(InfoBarSeverity.Error, "Carpeta no disponible", ex.Message);
            return;
        }

        App.Instance.Settings.Save(settings);
        RefreshStatus();

        var snapshot = App.Instance.Servers.GetSnapshot();
        if (snapshot.Ftp.IsRunning && !settings.Ftp.Enabled)
        {
            await App.Instance.Servers.StopFtpAsync();
            ShowBar(InfoBarSeverity.Informational, "Guardado", "El servidor FTP se detuvo porque está desactivado.");
        }
        else if (snapshot.Ftp.IsRunning)
        {
            ShowBar(
                InfoBarSeverity.Warning,
                "Cambios guardados",
                "Reinicia el servidor FTP para aplicar el nuevo puerto o los permisos.",
                "Reiniciar ahora");
        }
        else
        {
            ShowBar(InfoBarSeverity.Success, "Cambios guardados", "Se aplicarán la próxima vez que inicies el servidor.");
        }

        RefreshStatus();
    }

    private async void OnStartClick(object sender, RoutedEventArgs e)
    {
        ReadControls();
        var settings = App.Instance.Settings.Current;
        if (!settings.Ftp.Enabled)
        {
            ShowBar(InfoBarSeverity.Warning, "FTP desactivado", "Activa el servidor FTP antes de iniciarlo.");
            return;
        }

        var validation = WithoutSftpIssues(SettingsValidator.Validate(settings));
        if (validation.HasErrors)
        {
            ShowBar(InfoBarSeverity.Error, "Revisa la configuración", validation.ToDisplayText());
            return;
        }

        if (!NetworkUtilities.IsPortAvailable(settings.Ftp.Port))
        {
            ShowBar(InfoBarSeverity.Error, "Puerto ocupado", $"El puerto {settings.Ftp.Port} ya está en uso.");
            return;
        }

        try
        {
            Directory.CreateDirectory(settings.RootFolder);
            App.Instance.Settings.Save(settings);
        }
        catch (Exception ex)
        {
            ShowBar(InfoBarSeverity.Error, "No se pudo preparar la carpeta", ex.Message);
            return;
        }

        await RunBusyAsync(async () =>
        {
            await App.Instance.Servers.StartFtpAsync(RuntimeSettings.FromSettings(settings));
            ShowBar(InfoBarSeverity.Success, "FTP en marcha", $"Escuchando en el puerto {settings.Ftp.Port}.");
        });
    }

    private async void OnStopClick(object sender, RoutedEventArgs e)
    {
        await RunBusyAsync(async () =>
        {
            await App.Instance.Servers.StopFtpAsync();
            ShowBar(InfoBarSeverity.Informational, "FTP detenido", "El servidor FTP ya no acepta conexiones.");
        });
    }

    private async void OnRestartClick(object sender, RoutedEventArgs e)
    {
        await RestartFtpAsync();
    }

    private async Task RestartFtpAsync()
    {
        ReadControls();
        var settings = App.Instance.Settings.Current;
        var validation = WithoutSftpIssues(SettingsValidator.Validate(settings));
        if (validation.HasErrors)
        {
            ShowBar(InfoBarSeverity.Error, "Revisa la configuración", validation.ToDisplayText());
            return;
        }

        try
        {
            Directory.CreateDirectory(settings.RootFolder);
            App.Instance.Settings.Save(settings);
        }
        catch (Exception ex)
        {
            ShowBar(InfoBarSeverity.Error, "No se pudo preparar la carpeta", ex.Message);
            return;
        }

        await RunBusyAsync(async () =>
        {
            await App.Instance.Servers.StopFtpAsync();
            if (settings.Ftp.Enabled)
            {
                await App.Instance.Servers.StartFtpAsync(RuntimeSettings.FromSettings(settings));
                ShowBar(InfoBarSeverity.Success, "FTP reiniciado", $"Escuchando en el puerto {settings.Ftp.Port}.");
            }
            else
            {
                ShowBar(InfoBarSeverity.Informational, "FTP detenido", "El servidor está desactivado.");
            }
        });
    }

    private async Task RunBusyAsync(Func<Task> action)
    {
        if (_busy)
        {
            return;
        }

        _busy = true;
        RefreshStatus();
        try
        {
            await action();
        }
        catch (Exception ex)
        {
            ShowBar(InfoBarSeverity.Error, "Operación fallida", ex.Message);
        }
        finally
        {
            _busy = false;
            RefreshStatus();
        }
    }

    private async void OnBrowseClick(object sender, RoutedEventArgs e)
    {
        var path = await PickerHelper.PickFolderAsync(App.Instance.MainWindow);
        if (!string.IsNullOrWhiteSpace(path))
        {
            RootFolderBox.Text = path;
        }
    }

    private void OnEnabledToggled(object sender, RoutedEventArgs e) => RefreshStatus();

    private void OnGoToSftpClick(object sender, RoutedEventArgs e) =>
        App.Instance.MainWindow?.NavigateTo("sftp");

    private void OnServerStatusChanged() => DispatcherQueue.TryEnqueue(RefreshStatus);

    private void RefreshStatus()
    {
        if (!IsLoaded)
        {
            return;
        }

        var snapshot = App.Instance.Servers.GetSnapshot();
        var settings = App.Instance.Settings.Current;
        var running = snapshot.Ftp.IsRunning;
        var success = ResourceBrush("SystemFillColorSuccessBrush");
        var critical = ResourceBrush("SystemFillColorCriticalBrush");
        var muted = ResourceBrush("TextFillColorTertiaryBrush");

        StatusDot.Fill = running ? success : snapshot.Ftp.Error is not null ? critical : muted ?? StatusDot.Fill;
        StatusText.Text = running
            ? App.Instance.Localization.Translate("Activo")
            : snapshot.Ftp.Error is not null
                ? App.Instance.Localization.Translate("Con error")
                : App.Instance.Localization.Translate("Detenido");
        StatusText.Foreground = running
            ? success ?? StatusText.Foreground
            : snapshot.Ftp.Error is not null ? critical ?? StatusText.Foreground : StatusText.Foreground;
        StatusDetailText.Text = running
            ? $"Puerto {settings.Ftp.Port} · {snapshot.FtpActiveConnections} conectados"
            : EnabledToggle.IsOn
                ? App.Instance.Localization.Translate("Listo para iniciar.")
                : App.Instance.Localization.Translate("Desactivado en la configuración.");

        StartButton.Visibility = !running && EnabledToggle.IsOn ? Visibility.Visible : Visibility.Collapsed;
        StopButton.Visibility = running ? Visibility.Visible : Visibility.Collapsed;
        RestartButton.Visibility = running ? Visibility.Visible : Visibility.Collapsed;
        StartButton.IsEnabled = !_busy;
        StopButton.IsEnabled = !_busy;
        RestartButton.IsEnabled = !_busy;
    }

    private void ShowBar(InfoBarSeverity severity, string title, string message, string? actionText = null)
    {
        StatusBar.Severity = severity;
        StatusBar.Title = App.Instance.Localization.Translate(title);
        StatusBar.Message = App.Instance.Localization.Translate(message);
        StatusBar.IsOpen = true;

        if (actionText is null)
        {
            StatusBar.ActionButton = null;
            return;
        }

        var button = new Button
        {
            Content = actionText,
            Padding = new Thickness(10, 4, 10, 4),
            CornerRadius = new CornerRadius(6),
        };
        button.Click += async (_, _) => await RestartFtpAsync();
        StatusBar.ActionButton = button;
    }

    private static Brush? ResourceBrush(string key) =>
        Application.Current.Resources.TryGetValue(key, out var value) ? value as Brush : null;

    private static int ReadInt(NumberBox box, int fallback) =>
        double.IsNaN(box.Value) ? fallback : (int)Math.Round(box.Value);

    private static ValidationResult WithoutSftpIssues(ValidationResult source)
    {
        var result = new ValidationResult();
        foreach (var issue in source.Issues)
        {
            if (!issue.Field.Contains("Sftp", StringComparison.OrdinalIgnoreCase))
            {
                result.Issues.Add(issue);
            }
        }

        return result;
    }
}
