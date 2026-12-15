using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using WinRT.Interop;
using YFTPd.App.Pages;
using YFTPd.App.Services;
using YFTPd.Core.Models;
using YFTPd.Core.Services;
using YFTPd.Core.Validation;

namespace YFTPd.App;

public sealed partial class MainWindow : Window
{
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoMove = 0x0002;
    private const uint SwpNoActivate = 0x0010;
    private static readonly IntPtr HwndNotTopmost = new(-2);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);

    private bool _navigating;
    private TrayService? _tray;
    private bool _exiting;
    private bool _hidingToTray;
    private bool _trayBalloonShown;

    public MainWindow()
    {
        InitializeComponent();

        Title = "YFTPd — Servidor FTP y SFTP";
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        TrySetIcon();
        TrySetBackdrop();

        AppWindow.Resize(new SizeInt32(1875, 1225));
        CenterWindow();

        RootGrid.Loaded += OnRootLoaded;
        RootGrid.ActualThemeChanged += OnActualThemeChanged;
        Closed += OnClosed;
        AppWindow.Closing += OnAppWindowClosing;
        AppWindow.Changed += OnAppWindowChanged;

        App.Instance.Servers.StatusChanged += OnServerStatusChanged;
        ContentFrame.Navigated += OnContentFrameNavigated;
    }

    public string CurrentTag { get; private set; } = "dashboard";

    public void NavigateTo(string tag)
    {
        CurrentTag = tag;

        var item = FindNavigationItem(tag);
        if (item is not null && !ReferenceEquals(NavView.SelectedItem, item))
        {
            NavView.SelectedItem = item;
            return;
        }

        NavigateCore(tag);
    }

    private void OnRootLoaded(object sender, RoutedEventArgs e)
    {
        ClearAlwaysOnTop();
        App.Instance.Theme.ApplyToWindow(this);
        RefreshThemeIcon();
        NavigateTo(CurrentTag);
        ApplyLocalization();
        UpdateServerStatus();
        RefreshTraySettings();
    }

    private void ClearAlwaysOnTop()
    {
        try
        {
            var hwnd = WindowNative.GetWindowHandle(this);
            if (hwnd != IntPtr.Zero)
            {
                SetWindowPos(hwnd, HwndNotTopmost, 0, 0, 0, 0, SwpNoMove | SwpNoSize | SwpNoActivate);
            }
        }
        catch
        {
            // Si la API no está disponible, la ventana sigue funcionando.
        }
    }

    public void RefreshTraySettings()
    {
        if (_exiting)
        {
            return;
        }

        var settings = App.Instance.Settings.Current;
        if (settings.MinimizeToTray || settings.CloseToTray)
        {
            EnsureTray();
        }
        else
        {
            DisposeTray();
        }
    }

    private void EnsureTray()
    {
        if (_tray is not null)
        {
            return;
        }

        var tray = new TrayService(
            ShowFromTray,
            ExitFromTray,
            OpenRootFromTray,
            StartServersFromTrayAsync,
            StopServersFromTrayAsync,
            RestartServersFromTrayAsync,
            () => App.Instance.Servers.GetSnapshot());

        if (tray.Initialize())
        {
            _tray = tray;
        }
        else
        {
            tray.Dispose();
        }
    }

    private void DisposeTray()
    {
        _tray?.Dispose();
        _tray = null;
    }

    private void OnAppWindowClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (_exiting || Environment.HasShutdownStarted || !App.Instance.Settings.Current.CloseToTray)
        {
            return;
        }

        EnsureTray();
        if (_tray is null)
        {
            return;
        }

        args.Cancel = true;
        HideToTray();
    }

    private void OnAppWindowChanged(AppWindow sender, AppWindowChangedEventArgs args)
    {
        if (_exiting || !App.Instance.Settings.Current.MinimizeToTray)
        {
            return;
        }

        if (AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized })
        {
            HideToTray();
        }
    }

    private void HideToTray()
    {
        if (_hidingToTray)
        {
            return;
        }

        EnsureTray();
        if (_tray is null)
        {
            return;
        }

        _hidingToTray = true;
        try
        {
            AppWindow.Hide();
        }
        finally
        {
            _hidingToTray = false;
        }

        if (!_trayBalloonShown)
        {
            _tray.ShowBalloon(
                App.Instance.Localization.Translate("YFTPd"),
                App.Instance.Localization.Translate("YFTPd sigue ejecutándose en la bandeja del sistema."));
            _trayBalloonShown = true;
        }
    }

    internal void ShowFromTray()
    {
        AppWindow.Show();
        if (AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } presenter)
        {
            presenter.Restore();
        }

        Activate();
    }

    internal void ExitFromTray()
    {
        _exiting = true;
        DisposeTray();
        Close();
    }

    internal async Task StartServersFromTrayAsync()
    {
        var settings = App.Instance.Settings.Current;
        var validation = SettingsValidator.Validate(settings);
        var runtime = RuntimeSettings.FromSettings(settings);
        var startValidation = new ValidationResult();
        SettingsValidator.ValidateForStart(runtime, startValidation);
        var errors = validation.Issues.Concat(startValidation.Issues)
            .Where(issue => !issue.IsWarning)
            .Select(issue => issue.Message)
            .ToArray();

        if (errors.Length > 0)
        {
            throw new InvalidOperationException(string.Join(Environment.NewLine, errors));
        }

        var result = await App.Instance.Servers.StartEnabledAsync(runtime);
        if (result.Errors.Count > 0)
        {
            throw new InvalidOperationException(string.Join(Environment.NewLine, result.Errors));
        }
    }

    internal async Task StopServersFromTrayAsync()
    {
        await App.Instance.Servers.StopAllAsync();
    }

    internal async Task RestartServersFromTrayAsync()
    {
        await App.Instance.Servers.StopAllAsync();
        await StartServersFromTrayAsync();
    }

    internal void OpenRootFromTray()
    {
        try
        {
            var root = App.Instance.Settings.Current.Users
                .Where(user => user.Enabled)
                .Select(user => user.RootFolder)
                .FirstOrDefault();

            if (string.IsNullOrWhiteSpace(root))
            {
                _tray?.ShowBalloon("YFTPd", "No hay ningún usuario activo con carpeta raíz.", error: true);
                return;
            }

            Directory.CreateDirectory(root);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{root}\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            _tray?.ShowBalloon("YFTPd", ex.Message, error: true);
        }
    }

    private void OnContentFrameNavigated(object sender, Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        if (e.Content is FrameworkElement page)
        {
            page.Loaded += OnPageLoaded;
        }

        ApplyLocalization();
    }

    private void OnPageLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is DependencyObject page)
        {
            App.Instance.Localization.Apply(page);
        }
    }

    public void ApplyLocalization()
    {
        Title = App.Instance.Localization.Translate("YFTPd — Servidor FTP y SFTP");
        App.Instance.Localization.Apply(RootGrid);
        if (ContentFrame.Content is DependencyObject page)
        {
            App.Instance.Localization.Apply(page);
        }

        UpdateServerStatus();
    }

    public void RefreshAccent()
    {
        if (Application.Current.Resources.TryGetValue("AccentBrush", out var value) && value is Brush accent)
        {
            BrandIcon.Background = accent;
        }

        // Los controles comparten el brush mutable AccentBrush; no hace falta
        // recargar la página ni reiniciar la aplicación.
    }

    private void OnActualThemeChanged(FrameworkElement sender, object args)
    {
        App.Instance.Theme.UpdateTitleBar(this, App.Instance.Theme.IsEffectivelyDark(RootGrid));
        RefreshThemeIcon();
    }

    private void OnNavigationSelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItemContainer is NavigationViewItem { Tag: string tag })
        {
            NavigateCore(tag);
        }
    }

    private void NavigateCore(string tag)
    {
        if (_navigating)
        {
            return;
        }

        var pageType = tag switch
        {
            "ftp" => typeof(FtpPage),
            "sftp" => typeof(SftpPage),
            "account" => typeof(AccountPage),
            "logs" => typeof(LogsPage),
            "settings" => typeof(SettingsPage),
            _ => typeof(DashboardPage),
        };

        CurrentTag = tag;

        if (ContentFrame.CurrentSourcePageType == pageType)
        {
            return;
        }

        _navigating = true;
        try
        {
            ContentFrame.Navigate(pageType);
        }
        finally
        {
            _navigating = false;
        }
    }

    private NavigationViewItem? FindNavigationItem(string tag)
    {
        return NavView.MenuItems
            .OfType<NavigationViewItem>()
            .Concat(NavView.FooterMenuItems.OfType<NavigationViewItem>())
            .FirstOrDefault(item => string.Equals(item.Tag as string, tag, StringComparison.Ordinal));
    }

    private void OnThemeButtonClick(object sender, RoutedEventArgs e)
    {
        App.Instance.Theme.ToggleLightDark(this);
        RefreshThemeIcon();
    }

    public void RefreshThemeIcon()
    {
        ThemeIcon.Glyph = App.Instance.Theme.IsEffectivelyDark(RootGrid) ? "\uE706" : "\uE708";
    }

    private void OnServerStatusChanged()
    {
        DispatcherQueue.TryEnqueue(UpdateServerStatus);
    }

    private void UpdateServerStatus()
    {
        var snapshot = App.Instance.Servers.GetSnapshot();
        var success = (Brush)Application.Current.Resources["SystemFillColorSuccessBrush"];
        var critical = (Brush)Application.Current.Resources["SystemFillColorCriticalBrush"];
        var stopped = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"];

        FtpStatusDot.Fill = snapshot.Ftp.IsRunning ? success : snapshot.Ftp.Error is not null ? critical : stopped;
        SftpStatusDot.Fill = snapshot.Sftp.IsRunning ? success : snapshot.Sftp.Error is not null ? critical : stopped;

        var ftpText = snapshot.Ftp.IsRunning
            ? App.Instance.Localization.Translate("FTP activo")
            : App.Instance.Localization.Translate("FTP detenido");
        var sftpText = snapshot.Sftp.IsRunning
            ? App.Instance.Localization.Translate("SFTP activo")
            : App.Instance.Localization.Translate("SFTP detenido");
        var summary = snapshot.AnyRunning
            ? $"{ftpText} · {sftpText}"
            : App.Instance.Localization.Translate("Servidores detenidos");

        ToolTipService.SetToolTip(StatusPill, summary);
        PaneStatusText.Text = snapshot.AnyRunning
            ? summary
            : App.Instance.Localization.Translate("Detenidos");
        PaneStatusDot.Fill = snapshot.AnyRunning
            ? success
            : snapshot.Ftp.Error is not null || snapshot.Sftp.Error is not null ? critical : stopped;
    }

    private void OnClosed(object sender, WindowEventArgs args)
    {
        _exiting = true;
        DisposeTray();
        App.Instance.Servers.StatusChanged -= OnServerStatusChanged;
        _ = App.Instance.HandleWindowClosedAsync(this);
    }

    private void TrySetIcon()
    {
        try
        {
            var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico");
            if (File.Exists(iconPath))
            {
                AppWindow.SetIcon(iconPath);
            }
        }
        catch
        {
            // El icono es opcional.
        }
    }

    private void TrySetBackdrop()
    {
        try
        {
            if (MicaController.IsSupported())
            {
                SystemBackdrop = new MicaBackdrop();
            }
            else if (DesktopAcrylicController.IsSupported())
            {
                SystemBackdrop = new DesktopAcrylicBackdrop();
            }
            else
            {
                RootGrid.Background = (Brush)Application.Current.Resources["ApplicationPageBackgroundThemeBrush"];
            }
        }
        catch
        {
            RootGrid.Background = (Brush)Application.Current.Resources["ApplicationPageBackgroundThemeBrush"];
        }
    }

    private void CenterWindow()
    {
        try
        {
            var display = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary);
            var work = display.WorkArea;
            var width = 1875;
            var height = 1225;
            var x = work.X + Math.Max(0, (work.Width - width) / 2);
            var y = work.Y + Math.Max(0, (work.Height - height) / 2);
            AppWindow.MoveAndResize(new RectInt32(x, y, width, height));
        }
        catch
        {
            // Si falla el centrado, la ventana sigue siendo usable.
        }
    }
}
