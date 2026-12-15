using System.Diagnostics;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using YFTPd.App.Helpers;
using YFTPd.Core.Models;
using YFTPd.Core.Validation;

namespace YFTPd.App.Pages;

public sealed partial class DashboardPage : Page
{
    private DispatcherQueueTimer? _refreshTimer;
    private DispatcherQueueTimer? _messageTimer;
    private bool _busy;
    private bool _revealPassword;

    public DashboardPage()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            Refresh();
            try
            {
                var rootPoint = PageRoot.TransformToVisual(this).TransformPoint(new Windows.Foundation.Point(0, 0));
                var scrollPoint = PageScroll.TransformToVisual(this).TransformPoint(new Windows.Foundation.Point(0, 0));
                YFTPd.App.StartupDiagnostics.Log($"Dashboard page={ActualWidth}x{ActualHeight} scroll={PageScroll.ActualWidth} root={PageRoot.ActualWidth} rootAt={rootPoint.X},{rootPoint.Y} scrollAt={scrollPoint.X},{scrollPoint.Y}");
            }
            catch (Exception ex)
            {
                YFTPd.App.StartupDiagnostics.Log("Dashboard layout: " + ex.Message);
            }
        };
    }

    protected override void OnNavigatedTo(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);

        App.Instance.Servers.StatusChanged += OnServerStatusChanged;

        _refreshTimer ??= DispatcherQueue.CreateTimer();
        _refreshTimer.Interval = TimeSpan.FromSeconds(2);
        _refreshTimer.Tick -= OnRefreshTimerTick;
        _refreshTimer.Tick += OnRefreshTimerTick;
        _refreshTimer.Start();

        Refresh();
    }

    protected override void OnNavigatedFrom(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        App.Instance.Servers.StatusChanged -= OnServerStatusChanged;
        _refreshTimer?.Stop();
        base.OnNavigatedFrom(e);
    }

    private void OnRefreshTimerTick(DispatcherQueueTimer sender, object args) => Refresh();

    private void OnServerStatusChanged() => DispatcherQueue.TryEnqueue(Refresh);

    private void Refresh()
    {
        if (!IsLoaded)
        {
            return;
        }

        var settings = App.Instance.Settings.Current;
        var snapshot = App.Instance.Servers.GetSnapshot();
        var address = NetworkUtilities.GetPrimaryLanAddress(App.Instance.Settings.Current.NetworkInterfaceId);

        LanAddressText.Text = address;
        RootPathText.Text = settings.RootFolder;
        HeroTitle.Text = App.Instance.Localization.Translate(
            snapshot.AnyRunning ? "Tus archivos están disponibles" : "Listo para compartir archivos");
        HeroSubtitle.Text = $"FTP :{settings.Ftp.Port} · SFTP :{settings.Sftp.Port} · {address}";
        HeroIcon.Glyph = snapshot.AnyRunning ? "\uE73E" : "\uE768";

        var pending = (settings.Ftp.Enabled && !snapshot.Ftp.IsRunning) ||
                      (settings.Sftp.Enabled && !snapshot.Sftp.IsRunning);

        StartAllButton.IsEnabled = !_busy && pending;
        StopAllButton.IsEnabled = !_busy && snapshot.AnyRunning;
        StartAllButton.Visibility = pending ? Visibility.Visible : Visibility.Collapsed;
        StopAllButton.Visibility = snapshot.AnyRunning ? Visibility.Visible : Visibility.Collapsed;

        FtpCardStatus.Text = App.Instance.Localization.Translate(snapshot.Ftp.IsRunning ? "Activo" : "Detenido");
        FtpCardDot.Fill = StatusBrush(snapshot.Ftp);
        FtpCardStatus.Foreground = snapshot.Ftp.IsRunning
            ? ResourceBrush("SystemFillColorSuccessBrush") ?? FtpCardStatus.Foreground
            : ResourceBrush("TextFillColorSecondaryBrush") ?? FtpCardStatus.Foreground;

        SftpCardStatus.Text = App.Instance.Localization.Translate(snapshot.Sftp.IsRunning ? "Activo" : "Detenido");
        SftpCardDot.Fill = StatusBrush(snapshot.Sftp);
        SftpCardStatus.Foreground = snapshot.Sftp.IsRunning
            ? ResourceBrush("SystemFillColorSuccessBrush") ?? SftpCardStatus.Foreground
            : ResourceBrush("TextFillColorSecondaryBrush") ?? SftpCardStatus.Foreground;

        FtpPortText.Text = settings.Ftp.Port.ToString();
        FtpConnectionsText.Text = snapshot.FtpActiveConnections.ToString();
        FtpTotalText.Text = snapshot.FtpTotalConnections.ToString();
        FtpUptimeText.Text = snapshot.Ftp.IsRunning
            ? $"{App.Instance.Localization.Translate("Activo desde las")} {Formatting.StartedAt(snapshot.Ftp.StartedAt)} · {Formatting.Uptime(snapshot.Ftp.StartedAt)}"
            : App.Instance.Localization.Translate("Sin actividad");

        SftpPortText.Text = settings.Sftp.Port.ToString();
        SftpConnectionsText.Text = snapshot.SftpActiveConnections.ToString();
        SftpUptimeText.Text = snapshot.Sftp.IsRunning ? Formatting.Uptime(snapshot.Sftp.StartedAt) : "—";

        var user = Uri.EscapeDataString(settings.Username);
        FtpUriText.Text = $"ftp://{user}@{address}:{settings.Ftp.Port}";
        SftpUriText.Text = $"sftp://{user}@{address}:{settings.Sftp.Port}";
        UsernameText.Text = settings.Username;
        PasswordText.Text = _revealPassword
            ? settings.Password
            : new string('•', Math.Clamp(settings.Password.Length, 8, 14));
    }

    private async void OnStartClick(object sender, RoutedEventArgs e)
    {
        if (_busy)
        {
            return;
        }

        var settings = App.Instance.Settings.Current;
        var validation = SettingsValidator.Validate(settings);
        if (validation.HasErrors)
        {
            await DialogHelper.ShowErrorAsync("Revisa la configuración", validation.ToDisplayText());
            return;
        }

        try
        {
            Directory.CreateDirectory(settings.RootFolder);
        }
        catch (Exception ex)
        {
            await DialogHelper.ShowErrorAsync("Carpeta raíz no disponible", ex.Message);
            return;
        }

        var runtime = RuntimeSettings.FromSettings(settings);
        var startValidation = new ValidationResult();
        SettingsValidator.ValidateForStart(runtime, startValidation);
        if (startValidation.HasErrors)
        {
            await DialogHelper.ShowErrorAsync("No se puede iniciar", startValidation.ToDisplayText());
            return;
        }

        SetBusy(true);
        try
        {
            var result = await App.Instance.Servers.StartEnabledAsync(runtime);
            if (result.Errors.Count > 0)
            {
                ShowMessage(InfoBarSeverity.Error, "No se pudo iniciar todo", string.Join(Environment.NewLine, result.Errors));
            }
            else
            {
                ShowMessage(InfoBarSeverity.Success, "Servidores en marcha", "Ya puedes conectarte con tu cliente FTP o SFTP.", autoClose: true);
            }
        }
        catch (Exception ex)
        {
            ShowMessage(InfoBarSeverity.Error, "Error al iniciar", ex.Message);
        }
        finally
        {
            SetBusy(false);
            Refresh();
        }
    }

    private async void OnStopClick(object sender, RoutedEventArgs e)
    {
        if (_busy)
        {
            return;
        }

        SetBusy(true);
        try
        {
            await App.Instance.Servers.StopAllAsync();
            ShowMessage(InfoBarSeverity.Informational, "Servidores detenidos", "Las conexiones activas se han cerrado.", autoClose: true);
        }
        catch (Exception ex)
        {
            ShowMessage(InfoBarSeverity.Error, "Error al detener", ex.Message);
        }
        finally
        {
            SetBusy(false);
            Refresh();
        }
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        StartProgress.IsActive = busy;
        StartProgress.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        StartAllButton.IsEnabled = !busy;
        StopAllButton.IsEnabled = !busy;
    }

    private void OnRefreshClick(object sender, RoutedEventArgs e) => Refresh();

    private void OnConfigureFtpClick(object sender, RoutedEventArgs e) =>
        App.Instance.MainWindow?.NavigateTo("ftp");

    private void OnConfigureSftpClick(object sender, RoutedEventArgs e) =>
        App.Instance.MainWindow?.NavigateTo("sftp");

    private void OnConfigureAccountClick(object sender, RoutedEventArgs e) =>
        App.Instance.MainWindow?.NavigateTo("account");

    private void OnRevealPasswordClick(object sender, RoutedEventArgs e)
    {
        _revealPassword = !_revealPassword;
        Refresh();
    }

    private void OnCopyFtpUriClick(object sender, RoutedEventArgs e)
    {
        ClipboardHelper.Copy(FtpUriText.Text);
        ShowMessage(InfoBarSeverity.Success, "Copiado", "La dirección FTP está en el portapapeles.", autoClose: true);
    }

    private void OnCopySftpUriClick(object sender, RoutedEventArgs e)
    {
        ClipboardHelper.Copy(SftpUriText.Text);
        ShowMessage(InfoBarSeverity.Success, "Copiado", "La dirección SFTP está en el portapapeles.", autoClose: true);
    }

    private void OnCopyPasswordClick(object sender, RoutedEventArgs e)
    {
        ClipboardHelper.Copy(App.Instance.Settings.Current.Password);
        ShowMessage(InfoBarSeverity.Success, "Contraseña copiada", "Guárdala en un lugar seguro.", autoClose: true);
    }

    private void OnOpenRootClick(object sender, RoutedEventArgs e)
    {
        try
        {
            var path = App.Instance.Settings.Current.RootFolder;
            Directory.CreateDirectory(path);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            ShowMessage(InfoBarSeverity.Warning, "No se pudo abrir la carpeta", ex.Message);
        }
    }

    private void ShowMessage(InfoBarSeverity severity, string title, string message, bool autoClose = false)
    {
        MessageBar.Severity = severity;
        MessageBar.Title = App.Instance.Localization.Translate(title);
        MessageBar.Message = App.Instance.Localization.Translate(message);
        MessageBar.IsOpen = true;

        if (!autoClose)
        {
            _messageTimer?.Stop();
            return;
        }

        _messageTimer ??= DispatcherQueue.CreateTimer();
        _messageTimer.Interval = TimeSpan.FromSeconds(4);
        _messageTimer.IsRepeating = false;
        _messageTimer.Tick -= OnMessageTimerTick;
        _messageTimer.Tick += OnMessageTimerTick;
        _messageTimer.Stop();
        _messageTimer.Start();
    }

    private void OnMessageTimerTick(DispatcherQueueTimer sender, object args)
    {
        MessageBar.IsOpen = false;
    }

    private static Brush? ResourceBrush(string key)
    {
        return Application.Current.Resources.TryGetValue(key, out var value) ? value as Brush : null;
    }

    private static Brush StatusBrush(ServerStatus status)
    {
        var key = status.IsRunning
            ? "SystemFillColorSuccessBrush"
            : status.Error is not null
                ? "SystemFillColorCriticalBrush"
                : "TextFillColorTertiaryBrush";

        return ResourceBrush(key) ?? ResourceBrush("TextFillColorTertiaryBrush")!;
    }
}
