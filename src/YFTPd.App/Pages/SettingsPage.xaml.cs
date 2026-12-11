using System.Diagnostics;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using YFTPd.App.Helpers;
using YFTPd.App.Services;
using Windows.UI;

namespace YFTPd.App.Pages;

public sealed partial class SettingsPage : Page
{
    private bool _loading;

    public SettingsPage()
    {
        InitializeComponent();
    }

    protected override void OnNavigatedTo(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        LoadFromSettings();
    }

    private void LoadFromSettings()
    {
        _loading = true;
        try
        {
            var appearance = App.Instance.Settings.Current.Appearance;
            ThemeSystemRadio.IsChecked = appearance.Theme == "System";
            ThemeLightRadio.IsChecked = appearance.Theme == "Light";
            ThemeDarkRadio.IsChecked = appearance.Theme == "Dark";
            StartOnLaunchToggle.IsOn = App.Instance.Settings.Current.StartServersOnLaunch;
            SettingsPathText.Text = App.Instance.Settings.DataDirectory;
            SelectLanguage(appearance.Language);
            PreviewLabel.Text = App.Instance.Localization.Translate("Vista previa");
            PreviewToggle.OnContent = App.Instance.Localization.Translate("Activado");
            PreviewToggle.OffContent = App.Instance.Localization.Translate("Desactivado");
            BuildAccentSwatches();
            UpdatePreviewCaption();
        }
        finally
        {
            _loading = false;
        }
    }

    private void OnThemeChecked(object sender, RoutedEventArgs e)
    {
        if (_loading || sender is not RadioButton { Tag: string theme })
        {
            return;
        }

        try
        {
            var window = App.Instance.MainWindow;
            if (window is null)
            {
                return;
            }

            var result = App.Instance.Theme.SetTheme(theme, window);
            App.Instance.MainWindow?.RefreshThemeIcon();

            if (!result.Applied)
            {
                App.Instance.Logs.Error("Apariencia", "Error al aplicar el tema: " + result.Error);
                YFTPd.App.StartupDiagnostics.Log("Error al aplicar el tema: " + result.Error);
                ShowStatus(InfoBarSeverity.Error, "No se pudo cambiar el tema", result.Error?.Message ?? "Error desconocido.");
                return;
            }

            UpdatePreviewCaption();
            UpdateAccentSelection(App.Instance.Settings.Current.Appearance.Accent);
            if (result.Error is not null)
            {
                App.Instance.Logs.Warn("Apariencia", "Tema aplicado pero no guardado: " + result.Error.Message);
                ShowStatus(InfoBarSeverity.Warning, "Tema aplicado", "No se pudo guardar la preferencia.");
            }
            else
            {
                ShowStatus(InfoBarSeverity.Success, "Tema actualizado", "La apariencia se ha aplicado a toda la aplicación.");
            }
        }
        catch (Exception ex)
        {
            App.Instance.Logs.Error("Apariencia", "Error al cambiar el tema: " + ex);
            YFTPd.App.StartupDiagnostics.Log("Error al cambiar el tema: " + ex);
            ShowStatus(InfoBarSeverity.Error, "No se pudo cambiar el tema", ex.Message);
        }
    }

    private void OnStartOnLaunchToggled(object sender, RoutedEventArgs e)
    {
        if (_loading)
        {
            return;
        }

        var settings = App.Instance.Settings.Current;
        settings.StartServersOnLaunch = StartOnLaunchToggle.IsOn;
        App.Instance.Settings.Save(settings);
        ShowStatus(
            InfoBarSeverity.Success,
            "Preferencia guardada",
            StartOnLaunchToggle.IsOn
                ? "Los servidores se iniciarán al abrir YFTPd."
                : "Los servidores no se iniciarán automáticamente.");
    }

    private async void OnAccentClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string key })
        {
            return;
        }

        if (string.Equals(App.Instance.Settings.Current.Appearance.Accent, key, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        try
        {
            var result = App.Instance.Theme.SetAccent(key);
            if (!result.Applied)
            {
                App.Instance.Logs.Error("Apariencia", "Error al aplicar el color: " + result.Error);
                YFTPd.App.StartupDiagnostics.Log("Error al aplicar el color: " + result.Error);
                ShowStatus(InfoBarSeverity.Error, "No se pudo cambiar el color", result.Error?.Message ?? "Error desconocido.");
                return;
            }

            UpdatePreviewButtonAccent();
            UpdatePreviewCaption();
            UpdateAccentSelection(key);
            App.Instance.MainWindow?.RefreshAccent();

            if (result.Error is not null)
            {
                App.Instance.Logs.Warn("Apariencia", "Color aplicado pero no guardado: " + result.Error.Message);
                ShowStatus(InfoBarSeverity.Error, "No se pudo guardar el color", "No se pudo guardar el color.");
                return;
            }
        }
        catch (Exception ex)
        {
            App.Instance.Logs.Error("Apariencia", "Error al cambiar el color: " + ex);
            YFTPd.App.StartupDiagnostics.Log("Error al cambiar el color: " + ex);
            ShowStatus(InfoBarSeverity.Error, "No se pudo cambiar el color", ex.Message);
            return;
        }

        var restart = await DialogHelper.ConfirmAsync(
            "Aplicar color de énfasis",
            "El color se aplicará a todos los controles al reiniciar YFTPd. Si hay servidores en marcha, se detendrán. ¿Quieres reiniciar ahora?",
            "Reiniciar ahora",
            "Más tarde");

        if (restart)
        {
            await App.Instance.RestartApplicationAsync();
            return;
        }

        ShowStatus(InfoBarSeverity.Success, "Color guardado", "Se aplicará al reiniciar YFTPd.");
    }

    private void UpdateAccentSelection(string key)
    {
        var isDark = IsDarkTheme();

        foreach (var button in AccentPanel.Children.OfType<Button>())
        {
            if (button.Tag is not string optionKey)
            {
                continue;
            }

            var option = AccentPalette.Get(optionKey);
            var selected = string.Equals(optionKey, key, StringComparison.OrdinalIgnoreCase);

            button.BorderBrush = new SolidColorBrush(selected
                ? (isDark ? Colors.White : Color.FromArgb(255, 15, 23, 42))
                : Color.FromArgb(60, 128, 128, 128));
            button.BorderThickness = new Thickness(selected ? 3 : 1);
            button.Content = selected
                ? new FontIcon
                {
                    Glyph = "\uE73E",
                    FontSize = 13,
                    Foreground = new SolidColorBrush(AccentPalette.ContrastForeground(option.Light)),
                }
                : null;
        }

        AccentNameText.Text = AccentPalette.Get(key).Name;
    }

    private void UpdatePreviewButtonAccent()
    {
        if (Application.Current.Resources.TryGetValue("AccentBrush", out var background) && background is Brush backgroundBrush)
        {
            PreviewButton.Background = backgroundBrush;
        }

        if (Application.Current.Resources.TryGetValue("AccentSurfaceForegroundBrush", out var foreground) && foreground is Brush foregroundBrush)
        {
            PreviewButton.Foreground = foregroundBrush;
        }
    }

    private void SelectLanguage(string? code)
    {
        var normalized = code is "en" or "ca" or "fr" or "it" or "pt" or "es" ? code : "es";
        foreach (var item in LanguageCombo.Items.OfType<ComboBoxItem>())
        {
            if (string.Equals(item.Tag as string, normalized, StringComparison.OrdinalIgnoreCase))
            {
                LanguageCombo.SelectedItem = item;
                return;
            }
        }

        LanguageCombo.SelectedIndex = 0;
    }

    private void OnLanguageChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || LanguageCombo.SelectedItem is not ComboBoxItem { Tag: string code })
        {
            return;
        }

        if (string.Equals(code, App.Instance.Settings.Current.Appearance.Language, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        App.Instance.Localization.SetLanguage(code);
        App.Instance.MainWindow?.ApplyLocalization();
        PreviewLabel.Text = App.Instance.Localization.Translate("Vista previa");
        PreviewToggle.OnContent = App.Instance.Localization.Translate("Activado");
        PreviewToggle.OffContent = App.Instance.Localization.Translate("Desactivado");
        UpdatePreviewCaption();
    }

    private void BuildAccentSwatches()
    {
        if (AccentPanel is null)
        {
            return;
        }

        AccentPanel.Children.Clear();
        var current = App.Instance.Settings.Current.Appearance.Accent;
        var isDark = IsDarkTheme();

        foreach (var option in AccentPalette.All)
        {
            var color = option.Light;
            var selected = string.Equals(option.Key, current, StringComparison.OrdinalIgnoreCase);
            var contrast = AccentPalette.ContrastForeground(color);

            var button = new Button
            {
                Width = 40,
                Height = 40,
                MinWidth = 0,
                MinHeight = 0,
                Padding = new Thickness(0),
                CornerRadius = new CornerRadius(20),
                Background = new SolidColorBrush(color),
                BorderBrush = new SolidColorBrush(selected
                    ? (isDark ? Colors.White : Color.FromArgb(255, 15, 23, 42))
                    : Color.FromArgb(60, 128, 128, 128)),
                BorderThickness = new Thickness(selected ? 3 : 1),
                Tag = option.Key,
                Content = selected
                    ? new FontIcon
                    {
                        Glyph = "\uE73E",
                        FontSize = 13,
                        Foreground = new SolidColorBrush(contrast),
                    }
                    : null,
            };

            button.Click += OnAccentClick;
            ToolTipService.SetToolTip(button, option.Name);
            AutomationProperties.SetName(button, "Color " + option.Name);
            AccentPanel.Children.Add(button);
        }

        AccentNameText.Text = AccentPalette.Get(current).Name;
    }

    private void UpdatePreviewCaption()
    {
        var appearance = App.Instance.Settings.Current.Appearance;
        var text = appearance.Theme switch
        {
            "Light" => "Así se verá (claro)",
            "Dark" => "Así se verá (oscuro)",
            _ => "Así se verá (el tema del sistema)",
        };

        PreviewTitle.Text = App.Instance.Localization.Translate(text);
    }

    private void OnPreviewButtonClick(object sender, RoutedEventArgs e)
    {
        ShowStatus(InfoBarSeverity.Informational, "Vista previa", "Este botón usa el color de énfasis seleccionado.");
    }

    private void OnOpenSettingsFolderClick(object sender, RoutedEventArgs e)
    {
        try
        {
            var path = App.Instance.Settings.DataDirectory;
            Directory.CreateDirectory(path);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            ShowStatus(InfoBarSeverity.Error, "No se pudo abrir la carpeta", ex.Message);
        }
    }

    private void OnOpenRootFolderClick(object sender, RoutedEventArgs e)
    {
        try
        {
            var path = App.Instance.Settings.Current.RootFolder;
            Directory.CreateDirectory(path);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            ShowStatus(InfoBarSeverity.Error, "No se pudo abrir la carpeta", ex.Message);
        }
    }

    private bool IsDarkTheme()
    {
        return App.Instance.Settings.Current.Appearance.Theme switch
        {
            "Dark" => true,
            "Light" => false,
            _ => Application.Current.RequestedTheme == ApplicationTheme.Dark,
        };
    }

    private void ShowStatus(InfoBarSeverity severity, string title, string message)
    {
        StatusCard.Visibility = Visibility.Visible;
        StatusTitle.Text = App.Instance.Localization.Translate(title);
        StatusMessage.Text = App.Instance.Localization.Translate(message);

        var (glyph, brushKey) = severity switch
        {
            InfoBarSeverity.Success => ("\uE73E", "SystemFillColorSuccessBrush"),
            InfoBarSeverity.Warning => ("\uE7BA", "SystemFillColorCautionBrush"),
            InfoBarSeverity.Error => ("\uE783", "SystemFillColorCriticalBrush"),
            _ => ("\uE946", "SystemFillColorAttentionBrush"),
        };

        StatusIcon.Glyph = glyph;
        if (Application.Current.Resources.TryGetValue(brushKey, out var value) && value is Brush brush)
        {
            StatusIcon.Foreground = brush;
            StatusCard.BorderBrush = brush;
        }
    }

    private void OnStatusCloseClick(object sender, RoutedEventArgs e)
    {
        StatusCard.Visibility = Visibility.Collapsed;
    }
}
