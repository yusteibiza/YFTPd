using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using YFTPd.App.Helpers;
using YFTPd.Core.Models;
using YFTPd.Core.Services;
using YFTPd.Core.Validation;

namespace YFTPd.App.Pages;

public sealed partial class AccountPage : Page
{
    private bool _busy;

    public AccountPage()
    {
        InitializeComponent();
    }

    protected override void OnNavigatedTo(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        App.Instance.Servers.StatusChanged += OnServerStatusChanged;
        LoadFromSettings();
    }

    protected override void OnNavigatedFrom(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        App.Instance.Servers.StatusChanged -= OnServerStatusChanged;
        base.OnNavigatedFrom(e);
    }

    private void LoadFromSettings()
    {
        var settings = App.Instance.Settings.Current;
        UsernameBox.Text = settings.Username;
        PasswordInput.Password = settings.Password;
        ReadOnlyToggle.IsOn = settings.ReadOnly;
    }

    private void ReadControls()
    {
        var settings = App.Instance.Settings.Current;
        settings.Username = UsernameBox.Text.Trim();
        settings.Password = PasswordInput.Password;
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
        var validation = SettingsValidator.Validate(settings);
        if (validation.HasErrors)
        {
            ShowBar(InfoBarSeverity.Error, "Revisa los datos", validation.ToDisplayText());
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

        var snapshot = App.Instance.Servers.GetSnapshot();
        if (snapshot.AnyRunning)
        {
            ShowBar(
                InfoBarSeverity.Warning,
                "Datos guardados",
                "El usuario y la contraseña se aplican al reiniciar los servidores. Las conexiones actuales siguen abiertas.",
                "Reiniciar ahora");
        }
        else
        {
            ShowBar(InfoBarSeverity.Success, "Datos guardados", "La cuenta se usará la próxima vez que inicies los servidores.");
        }
    }

    private void OnGeneratePasswordClick(object sender, RoutedEventArgs e)
    {
        PasswordInput.Password = PasswordGenerator.Create(16);
        ShowBar(InfoBarSeverity.Success, "Contraseña generada", "Pulsa Guardar cambios para aplicarla.");
    }

    private void OnCopyPasswordClick(object sender, RoutedEventArgs e)
    {
        ClipboardHelper.Copy(PasswordInput.Password);
        ShowBar(InfoBarSeverity.Success, "Contraseña copiada", "Guárdala en un lugar seguro.");
    }

    private async Task RestartServersAsync()
    {
        ReadControls();
        var settings = App.Instance.Settings.Current;
        var validation = SettingsValidator.Validate(settings);
        if (validation.HasErrors)
        {
            ShowBar(InfoBarSeverity.Error, "Revisa los datos", validation.ToDisplayText());
            return;
        }

        try
        {
            Directory.CreateDirectory(settings.RootFolder);
            App.Instance.Settings.Save(settings);
        }
        catch (Exception ex)
        {
            ShowBar(InfoBarSeverity.Error, "No se pudo guardar", ex.Message);
            return;
        }

        if (_busy)
        {
            return;
        }

        _busy = true;
        try
        {
            await App.Instance.Servers.StopAllAsync();
            var result = await App.Instance.Servers.StartEnabledAsync(RuntimeSettings.FromSettings(settings));
            if (result.Errors.Count > 0)
            {
                ShowBar(InfoBarSeverity.Error, "No se pudo reiniciar todo", string.Join(Environment.NewLine, result.Errors));
            }
            else
            {
                ShowBar(InfoBarSeverity.Success, "Servidores reiniciados", "La nueva cuenta ya está activa.");
            }
        }
        catch (Exception ex)
        {
            ShowBar(InfoBarSeverity.Error, "Error al reiniciar", ex.Message);
        }
        finally
        {
            _busy = false;
        }
    }

    private void OnServerStatusChanged()
    {
        // La acción de reinicio se ofrece en el propio mensaje; no hace falta refrescar la página.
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
        button.Click += async (_, _) => await RestartServersAsync();
        StatusBar.ActionButton = button;
    }
}
