using System.Diagnostics;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using YFTPd.App.Helpers;
using YFTPd.App.Services;
using YFTPd.Core.Validation;
using Microsoft.UI.Text;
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
            MinimizeToTrayToggle.IsOn = App.Instance.Settings.Current.MinimizeToTray;
            CloseToTrayToggle.IsOn = App.Instance.Settings.Current.CloseToTray;
            BuildNetworkInterfaces();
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

    private void BuildNetworkInterfaces()
    {
        NetworkInterfaceCombo.Items.Clear();
        var automatic = new ComboBoxItem
        {
            Content = App.Instance.Localization.Translate("Automática (predeterminada)"),
            Tag = string.Empty,
        };
        NetworkInterfaceCombo.Items.Add(automatic);

        ComboBoxItem? selected = automatic;
        var selectedId = App.Instance.Settings.Current.NetworkInterfaceId;

        foreach (var option in NetworkUtilities.GetNetworkInterfaces())
        {
            var label = $"{option.Name} — {option.Address}";
            if (option.IsDefault)
            {
                label += " · " + App.Instance.Localization.Translate("predeterminada");
            }

            var item = new ComboBoxItem
            {
                Content = label,
                Tag = option.Id,
            };
            NetworkInterfaceCombo.Items.Add(item);

            if (!string.IsNullOrWhiteSpace(selectedId) &&
                string.Equals(option.Id, selectedId, StringComparison.OrdinalIgnoreCase))
            {
                selected = item;
            }
        }

        NetworkInterfaceCombo.SelectedItem = selected;
    }

    private void OnNetworkInterfaceChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading)
        {
            return;
        }

        var settings = App.Instance.Settings.Current;
        settings.NetworkInterfaceId = NetworkInterfaceCombo.SelectedItem is ComboBoxItem { Tag: string id }
            ? id
            : string.Empty;
        App.Instance.Settings.Save(settings);
        ShowStatus(
            InfoBarSeverity.Success,
            "Tarjeta de red guardada",
            "Reinicia los servidores para aplicar la dirección local al modo pasivo FTP.");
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

    private void OnTraySettingToggled(object sender, RoutedEventArgs e)
    {
        if (_loading)
        {
            return;
        }

        var settings = App.Instance.Settings.Current;
        settings.MinimizeToTray = MinimizeToTrayToggle.IsOn;
        settings.CloseToTray = CloseToTrayToggle.IsOn;
        App.Instance.Settings.Save(settings);
        App.Instance.MainWindow?.RefreshTraySettings();
        ShowStatus(InfoBarSeverity.Success, "Preferencia guardada", "La opción de bandeja del sistema se ha actualizado.");
    }

    private void OnAccentClick(object sender, RoutedEventArgs e)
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

        ShowStatus(InfoBarSeverity.Success, "Color actualizado", "El color se ha aplicado al instante.");
    }

    private void UpdateAccentSelection(string key)
    {
        var isDark = IsDarkTheme();
        var selectedBackground = Application.Current.Resources.TryGetValue("ControlFillColorSecondaryBrush", out var fill)
            ? fill as Brush
            : null;

        foreach (var tile in AccentPanel.Children.OfType<Border>())
        {
            if (tile.Child is not StackPanel item)
            {
                continue;
            }

            var button = item.Children.OfType<Button>().FirstOrDefault();
            var label = item.Children.OfType<TextBlock>().FirstOrDefault();
            if (button?.Tag is not string optionKey)
            {
                continue;
            }

            var option = AccentPalette.Get(optionKey);
            var selected = string.Equals(optionKey, key, StringComparison.OrdinalIgnoreCase);

            tile.Background = selected ? selectedBackground : null;
            button.BorderBrush = new SolidColorBrush(selected
                ? (isDark ? Colors.White : Color.FromArgb(255, 15, 23, 42))
                : Color.FromArgb(60, 128, 128, 128));
            button.BorderThickness = new Thickness(selected ? 3 : 1);
            button.Content = selected
                ? new FontIcon
                {
                    Glyph = "\uE73E",
                    FontSize = 12,
                    Foreground = new SolidColorBrush(AccentPalette.ContrastForeground(option.Light)),
                }
                : null;

            if (label is not null)
            {
                label.FontWeight = selected ? FontWeights.SemiBold : FontWeights.Normal;
                label.Foreground = (Brush)Application.Current.Resources[
                    selected ? "TextFillColorPrimaryBrush" : "TextFillColorSecondaryBrush"];
            }
        }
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
        var selectedBackground = Application.Current.Resources.TryGetValue("ControlFillColorSecondaryBrush", out var fill)
            ? fill as Brush
            : null;

        foreach (var option in AccentPalette.All)
        {
            var color = option.Light;
            var selected = string.Equals(option.Key, current, StringComparison.OrdinalIgnoreCase);
            var contrast = AccentPalette.ContrastForeground(color);

            var button = new Button
            {
                Width = 36,
                Height = 36,
                MinWidth = 0,
                MinHeight = 0,
                Padding = new Thickness(0),
                CornerRadius = new CornerRadius(18),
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
                        FontSize = 12,
                        Foreground = new SolidColorBrush(contrast),
                    }
                    : null,
            };

            button.Click += OnAccentClick;
            ToolTipService.SetToolTip(button, option.Name);
            AutomationProperties.SetName(button, "Color " + option.Name);

            var label = new TextBlock
            {
                Text = option.Name,
                MaxWidth = 64,
                FontSize = 10,
                TextAlignment = TextAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
            };

            var item = new StackPanel
            {
                Spacing = 4,
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            item.Children.Add(button);
            item.Children.Add(label);

            var tile = new Border
            {
                MinWidth = 48,
                Padding = new Thickness(4, 6, 4, 6),
                CornerRadius = new CornerRadius(8),
                Background = selected ? selectedBackground : null,
                Child = item,
            };

            AccentPanel.Children.Add(tile);
        }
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

        StatusCard.StartBringIntoView();
    }

    private void OnStatusCloseClick(object sender, RoutedEventArgs e)
    {
        StatusCard.Visibility = Visibility.Collapsed;
    }
}
