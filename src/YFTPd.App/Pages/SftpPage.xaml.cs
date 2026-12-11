using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using YFTPd.App.Helpers;
using YFTPd.Core.Models;
using YFTPd.Core.Validation;

namespace YFTPd.App.Pages;

public sealed partial class SftpPage : Page
{
    private bool _busy;

    public SftpPage()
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
        EnabledToggle.IsOn = settings.Sftp.Enabled;
        PortBox.Value = settings.Sftp.Port;
        MaxConnectionsBox.Value = settings.Sftp.MaxConnections;
        IdleTimeoutBox.Value = settings.Sftp.IdleTimeoutSeconds;
        RootFolderBox.Text = settings.RootFolder;
        ReadOnlyToggle.IsOn = settings.ReadOnly;
    }

    private void ReadControls()
    {
        var settings = App.Instance.Settings.Current;
        settings.Sftp.Enabled = EnabledToggle.IsOn;
        settings.Sftp.Port = ReadInt(PortBox, settings.Sftp.Port);
        settings.Sftp.MaxConnections = ReadInt(MaxConnectionsBox, settings.Sftp.MaxConnections);
        settings.Sftp.IdleTimeoutSeconds = ReadInt(IdleTimeoutBox, settings.Sftp.IdleTimeoutSeconds);
        settings.RootFolder = RootFolderBox.Text.Trim();
        settings.ReadOnly = ReadOnlyToggle.IsOn;
    }

    private async void OnSaveClick(object sender, RoutedEventArgs e)
    {
        if (_busy)
        {
            return;
        }

        ReadControls();
        var settings = App.Instance.Settings.Current;
        var validation = WithoutFtpIssues(SettingsValidator.Validate(settings));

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
        if (snapshot.Sftp.IsRunning && !settings.Sftp.Enabled)
        {
            await App.Instance.Servers.StopSftpAsync();
            ShowBar(InfoBarSeverity.Informational, "Guardado", "El servidor SFTP se detuvo porque está desactivado.");
        }
        else if (snapshot.Sftp.IsRunning)
        {
            ShowBar(
                InfoBarSeverity.Warning,
                "Cambios guardados",
                "Reinicia el servidor SFTP para aplicar el nuevo puerto o los permisos.",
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
        if (!settings.Sftp.Enabled)
        {
            ShowBar(InfoBarSeverity.Warning, "SFTP desactivado", "Activa el servidor SFTP antes de iniciarlo.");
            return;
        }

        var validation = WithoutFtpIssues(SettingsValidator.Validate(settings));
        if (validation.HasErrors)
        {
            ShowBar(InfoBarSeverity.Error, "Revisa la configuración", validation.ToDisplayText());
            return;
        }

        if (!NetworkUtilities.IsPortAvailable(settings.Sftp.Port))
        {
            ShowBar(InfoBarSeverity.Error, "Puerto ocupado", $"El puerto {settings.Sftp.Port} ya está en uso.");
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
            await App.Instance.Servers.StartSftpAsync(RuntimeSettings.FromSettings(settings));
            ShowBar(InfoBarSeverity.Success, "SFTP en marcha", $"Escuchando en el puerto {settings.Sftp.Port}.");
        });
    }

    private async void OnStopClick(object sender, RoutedEventArgs e)
    {
        await RunBusyAsync(async () =>
        {
            await App.Instance.Servers.StopSftpAsync();
            ShowBar(InfoBarSeverity.Informational, "SFTP detenido", "El servidor SFTP ya no acepta conexiones.");
        });
    }

    private async void OnRestartClick(object sender, RoutedEventArgs e) => await RestartSftpAsync();

    private async Task RestartSftpAsync()
    {
        ReadControls();
        var settings = App.Instance.Settings.Current;
        var validation = WithoutFtpIssues(SettingsValidator.Validate(settings));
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
            await App.Instance.Servers.StopSftpAsync();
            if (settings.Sftp.Enabled)
            {
                await App.Instance.Servers.StartSftpAsync(RuntimeSettings.FromSettings(settings));
                ShowBar(InfoBarSeverity.Success, "SFTP reiniciado", $"Escuchando en el puerto {settings.Sftp.Port}.");
            }
            else
            {
                ShowBar(InfoBarSeverity.Informational, "SFTP detenido", "El servidor está desactivado.");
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

    private void OnGoToFtpClick(object sender, RoutedEventArgs e) =>
        App.Instance.MainWindow?.NavigateTo("ftp");

    private void OnServerStatusChanged() => DispatcherQueue.TryEnqueue(RefreshStatus);

    private void RefreshStatus()
    {
        if (!IsLoaded)
        {
            return;
        }

        var snapshot = App.Instance.Servers.GetSnapshot();
        var settings = App.Instance.Settings.Current;
        var running = snapshot.Sftp.IsRunning;
        var success = ResourceBrush("SystemFillColorSuccessBrush");
        var critical = ResourceBrush("SystemFillColorCriticalBrush");
        var muted = ResourceBrush("TextFillColorTertiaryBrush");

        StatusDot.Fill = running ? success : snapshot.Sftp.Error is not null ? critical : muted ?? StatusDot.Fill;
        StatusText.Text = running
            ? App.Instance.Localization.Translate("Activo")
            : snapshot.Sftp.Error is not null
                ? App.Instance.Localization.Translate("Con error")
                : App.Instance.Localization.Translate("Detenido");
        StatusText.Foreground = running
            ? success ?? StatusText.Foreground
            : snapshot.Sftp.Error is not null ? critical ?? StatusText.Foreground : StatusText.Foreground;
        StatusDetailText.Text = running
            ? $"Puerto {settings.Sftp.Port} · {snapshot.SftpActiveConnections} conectados"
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
        button.Click += async (_, _) => await RestartSftpAsync();
        StatusBar.ActionButton = button;
    }

    private static Brush? ResourceBrush(string key) =>
        Application.Current.Resources.TryGetValue(key, out var value) ? value as Brush : null;

    private static int ReadInt(NumberBox box, int fallback) =>
        double.IsNaN(box.Value) ? fallback : (int)Math.Round(box.Value);

    private static ValidationResult WithoutFtpIssues(ValidationResult source)
    {
        var result = new ValidationResult();
        foreach (var issue in source.Issues)
        {
            if (!issue.Field.Contains("Ftp", StringComparison.OrdinalIgnoreCase) &&
                !issue.Field.Equals("Passive", StringComparison.OrdinalIgnoreCase))
            {
                result.Issues.Add(issue);
            }
        }

        return result;
    }
}
