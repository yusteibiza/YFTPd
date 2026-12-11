using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using YFTPd.Core.Services;

namespace YFTPd.App.Services;

public sealed record AppearanceChangeResult(bool Applied, Exception? Error);

public sealed class ThemeManager
{
    private readonly SettingsService _settings;

    public ThemeManager(SettingsService settings)
    {
        _settings = settings;
    }

    public ElementTheme RequestedTheme => _settings.Current.Appearance.Theme switch
    {
        "Light" => ElementTheme.Light,
        "Dark" => ElementTheme.Dark,
        _ => ElementTheme.Default,
    };

    public bool IsEffectivelyDark(FrameworkElement root)
    {
        return RequestedTheme switch
        {
            ElementTheme.Dark => true,
            ElementTheme.Light => false,
            _ => root.ActualTheme == ElementTheme.Dark ||
                 (root.ActualTheme == ElementTheme.Default && Application.Current.RequestedTheme == ApplicationTheme.Dark),
        };
    }

    public bool SystemIsDark => Application.Current.RequestedTheme == ApplicationTheme.Dark;

    public void ApplyAccent(bool isDark, bool includeSystemAccent = false)
    {
        var option = AccentPalette.Get(_settings.Current.Appearance.Accent);

        // Los brushes propios se pueden actualizar en caliente.
        var accent = option.Light;
        var foreground = AccentPalette.ContrastForeground(accent);
        var resources = Application.Current.Resources;

        resources["AccentBrush"] = new SolidColorBrush(accent);
        resources["AccentSoftBrush"] = new SolidColorBrush(Color.FromArgb(36, accent.R, accent.G, accent.B));
        resources["AccentForegroundBrush"] = new SolidColorBrush(foreground);
        resources["AccentSurfaceBrush"] = new SolidColorBrush(option.Light);
        resources["AccentSurfaceForegroundBrush"] = new SolidColorBrush(Color.FromArgb(255, 255, 255, 255));

        if (!includeSystemAccent)
        {
            return;
        }

        // Solo al arrancar (antes de crear la ventana) se sustituyen los
        // recursos globales de WinUI. Hacerlo con la ventana viva puede cerrar
        // la aplicación en algunos equipos.
        resources["SystemAccentColor"] = accent;
        resources["SystemAccentColorLight1"] = accent;
        resources["SystemAccentColorLight2"] = accent;
        resources["SystemAccentColorLight3"] = accent;
        resources["SystemAccentColorDark1"] = accent;
        resources["SystemAccentColorDark2"] = accent;
        resources["SystemAccentColorDark3"] = accent;

        resources["AccentFillColorDefaultBrush"] = new SolidColorBrush(accent);
        resources["AccentFillColorSecondaryBrush"] = new SolidColorBrush(accent) { Opacity = 0.9 };
        resources["AccentFillColorTertiaryBrush"] = new SolidColorBrush(accent) { Opacity = 0.8 };
        resources["AccentFillColorSelectedTextBackgroundBrush"] = new SolidColorBrush(accent);
        resources["SystemControlHighlightAccentBrush"] = new SolidColorBrush(accent);
        resources["TextOnAccentFillColorDefaultBrush"] = new SolidColorBrush(foreground);
        resources["TextOnAccentFillColorSecondaryBrush"] = new SolidColorBrush(foreground) { Opacity = 0.9 };
        resources["TextOnAccentFillColorDisabledBrush"] = new SolidColorBrush(foreground) { Opacity = 0.45 };
        resources["TextControlSelectionHighlightColor"] = new SolidColorBrush(accent);
        resources["TextControlBorderBrushFocused"] = new SolidColorBrush(accent);
    }

    public void ApplyToWindow(Window window)
    {
        if (window.Content is not FrameworkElement root)
        {
            return;
        }

        root.RequestedTheme = RequestedTheme;
        UpdateTitleBar(window, IsEffectivelyDark(root));
    }

    public void UpdateTitleBar(Window window, bool isDark)
    {
        try
        {
            var titleBar = window.AppWindow.TitleBar;
            var foreground = isDark ? Colors.White : Color.FromArgb(255, 15, 23, 42);
            var inactive = isDark ? Color.FromArgb(255, 170, 170, 170) : Color.FromArgb(255, 95, 99, 104);

            titleBar.ButtonBackgroundColor = Colors.Transparent;
            titleBar.ButtonInactiveBackgroundColor = Colors.Transparent;
            titleBar.ButtonForegroundColor = foreground;
            titleBar.ButtonInactiveForegroundColor = inactive;
            titleBar.ButtonHoverBackgroundColor = isDark
                ? Color.FromArgb(35, 255, 255, 255)
                : Color.FromArgb(20, 0, 0, 0);
            titleBar.ButtonHoverForegroundColor = foreground;
            titleBar.ButtonPressedBackgroundColor = isDark
                ? Color.FromArgb(55, 255, 255, 255)
                : Color.FromArgb(35, 0, 0, 0);
            titleBar.ButtonPressedForegroundColor = foreground;
        }
        catch
        {
            // La barra de título es opcional; nunca debe cerrar la aplicación.
        }
    }

    public AppearanceChangeResult SetTheme(string theme, Window window)
    {
        if (theme is not ("System" or "Light" or "Dark"))
        {
            theme = "System";
        }

        _settings.Current.Appearance.Theme = theme;

        // Primero se aplica el tema; guardar la configuración es secundario.
        // Así un problema de permisos en la carpeta raíz no impide cambiar la apariencia.
        try
        {
            ApplyToWindow(window);
        }
        catch (Exception ex)
        {
            return new AppearanceChangeResult(false, ex);
        }

        try
        {
            _settings.Save(_settings.Current);
            return new AppearanceChangeResult(true, null);
        }
        catch (Exception ex)
        {
            return new AppearanceChangeResult(true, ex);
        }
    }

    public void ToggleLightDark(Window window)
    {
        var isDark = IsEffectivelyDark((FrameworkElement)window.Content);
        SetTheme(isDark ? "Light" : "Dark", window);
    }

    public AppearanceChangeResult SetAccent(string key)
    {
        _settings.Current.Appearance.Accent = AccentPalette.Get(key).Key;

        try
        {
            ApplyAccent(SystemIsDark);
        }
        catch (Exception ex)
        {
            return new AppearanceChangeResult(false, ex);
        }

        try
        {
            _settings.Save(_settings.Current);
            return new AppearanceChangeResult(true, null);
        }
        catch (Exception ex)
        {
            return new AppearanceChangeResult(true, ex);
        }
    }
}
