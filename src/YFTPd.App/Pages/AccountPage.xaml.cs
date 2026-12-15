using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Storage.Pickers;
using WinRT.Interop;
using YFTPd.App.Helpers;
using YFTPd.Core.Models;
using YFTPd.Core.Services;
using YFTPd.Core.Validation;

namespace YFTPd.App.Pages;

public sealed partial class AccountPage : Page
{
    private readonly ObservableCollection<UserAccountSettings> _users = new();
    private UserAccountSettings? _selected;
    private bool _loading;
    private bool _busy;

    public AccountPage()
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
            _users.Clear();
            foreach (var user in App.Instance.Settings.Current.Users)
            {
                _users.Add(user);
            }

            UsersList.ItemsSource = _users;
            EmptyUsersText.Visibility = _users.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

            if (_users.Count > 0)
            {
                _selected = _users[0];
                UsersList.SelectedIndex = 0;
                LoadEditor(_users[0]);
            }
            else
            {
                EditorCard.Visibility = Visibility.Collapsed;
                _selected = null;
            }
        }
        finally
        {
            _loading = false;
        }
    }

    private void OnUserSelected(object sender, SelectionChangedEventArgs e)
    {
        if (_loading)
        {
            return;
        }

        _selected = UsersList.SelectedItem as UserAccountSettings;
        if (_selected is null)
        {
            EditorCard.Visibility = Visibility.Collapsed;
            return;
        }

        LoadEditor(_selected);
    }

    private void LoadEditor(UserAccountSettings user)
    {
        UsernameBox.Text = user.Username;
        PasswordInput.Password = user.Password;
        RootFolderBox.Text = user.RootFolder;
        ReadOnlyToggle.IsOn = user.ReadOnly;
        EnabledToggle.IsOn = user.Enabled;
        ReadOnlyStateText.Text = user.ReadOnly ? "Sí" : "No";
        EnabledStateText.Text = user.Enabled ? "Sí" : "No";
        EditorCard.Visibility = Visibility.Visible;
    }

    private void OnReadOnlyToggled(object sender, RoutedEventArgs e)
    {
        ReadOnlyStateText.Text = ReadOnlyToggle.IsOn ? "Sí" : "No";
    }

    private void OnEnabledToggled(object sender, RoutedEventArgs e)
    {
        EnabledStateText.Text = EnabledToggle.IsOn ? "Sí" : "No";
    }

    private bool ReadEditor()
    {
        if (_selected is null)
        {
            return false;
        }

        _selected.Username = UsernameBox.Text.Trim();
        _selected.Password = PasswordInput.Password;
        _selected.RootFolder = RootFolderBox.Text.Trim();
        _selected.ReadOnly = ReadOnlyToggle.IsOn;
        _selected.Enabled = EnabledToggle.IsOn;
        return true;
    }

    private void OnAddUserClick(object sender, RoutedEventArgs e)
    {
        if (_busy)
        {
            return;
        }

        var name = "usuario";
        var suffix = 2;
        while (_users.Any(user => string.Equals(user.Username, name, StringComparison.OrdinalIgnoreCase)))
        {
            name = "usuario" + suffix++;
        }

        var firstRoot = _users.FirstOrDefault()?.RootFolder;
        var parent = string.IsNullOrWhiteSpace(firstRoot)
            ? AppSettings.DefaultRootFolder
            : Path.GetDirectoryName(firstRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
              ?? AppSettings.DefaultRootFolder;

        var user = new UserAccountSettings
        {
            Username = name,
            Password = PasswordGenerator.Create(16),
            RootFolder = Path.Combine(parent, name),
            ReadOnly = false,
            Enabled = true,
        };

        _users.Add(user);
        EmptyUsersText.Visibility = Visibility.Collapsed;
        UsersList.SelectedItem = user;
        LoadEditor(user);
        UsernameBox.Focus(FocusState.Programmatic);
        ShowStatus(InfoBarSeverity.Informational, "Nuevo usuario", "Revisa los datos y pulsa Guardar usuario.");
    }

    private async void OnSaveUserClick(object sender, RoutedEventArgs e)
    {
        if (!ReadEditor())
        {
            return;
        }

        await SaveUsersAsync("Usuario guardado", "Los datos se aplicarán al reiniciar los servidores.");
    }

    private async void OnDeleteUserClick(object sender, RoutedEventArgs e)
    {
        if (_selected is null || _busy)
        {
            return;
        }

        if (_users.Count(user => user.Enabled) <= 1 && _selected.Enabled)
        {
            ShowStatus(InfoBarSeverity.Error, "No se puede eliminar", "Debe quedar al menos un usuario activo.");
            return;
        }

        var confirm = await DialogHelper.ConfirmAsync(
            "Eliminar usuario",
            $"¿Quieres eliminar a '{_selected.Username}'? Esta acción no borra su carpeta, solo la cuenta.",
            "Eliminar",
            "Cancelar");

        if (!confirm)
        {
            return;
        }

        _users.Remove(_selected);
        _selected = null;
        EditorCard.Visibility = Visibility.Collapsed;
        UsersList.SelectedIndex = _users.Count > 0 ? 0 : -1;
        EmptyUsersText.Visibility = _users.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        await SaveUsersAsync("Usuario eliminado", "La cuenta se ha eliminado.");
    }

    private async Task SaveUsersAsync(string successTitle, string successMessage)
    {
        if (_busy)
        {
            return;
        }

        var settings = App.Instance.Settings.Current;
        settings.Users = _users.ToList();
        var validation = SettingsValidator.Validate(settings);
        if (validation.HasErrors)
        {
            ShowStatus(InfoBarSeverity.Error, "Revisa los datos", validation.ToDisplayText());
            return;
        }

        try
        {
            App.Instance.Settings.Save(settings);
        }
        catch (Exception ex)
        {
            ShowStatus(InfoBarSeverity.Error, "No se pudo guardar", ex.Message);
            return;
        }

        var selectedId = _selected?.Id;
        _loading = true;
        try
        {
            UsersList.ItemsSource = null;
            UsersList.ItemsSource = _users;
            var selected = _users.FirstOrDefault(user => user.Id == selectedId);
            UsersList.SelectedItem = selected ?? _users.FirstOrDefault();
        }
        finally
        {
            _loading = false;
        }

        _selected = UsersList.SelectedItem as UserAccountSettings;
        if (_selected is not null)
        {
            LoadEditor(_selected);
        }

        if (validation.HasWarnings)
        {
            ShowStatus(InfoBarSeverity.Warning, successTitle, validation.ToDisplayText());
            return;
        }

        ShowStatus(InfoBarSeverity.Success, successTitle, successMessage);

        // Los cambios de usuario y permisos solo se aplican al reiniciar los
        // servidores; hacerlo automáticamente evita que siga activo el modo
        // de solo lectura anterior.
        if (App.Instance.Servers.GetSnapshot().AnyRunning)
        {
            await RestartServersAsync();
        }
    }

    private async Task OfferRestartAsync()
    {
        if (!App.Instance.Servers.GetSnapshot().AnyRunning)
        {
            return;
        }

        var restart = await DialogHelper.ConfirmAsync(
            "Aplicar cambios",
            "Los usuarios y permisos se aplicarán a los servidores. Si hay conexiones abiertas, se cerrarán. ¿Quieres reiniciarlos ahora?",
            "Reiniciar ahora",
            "Más tarde");

        if (restart)
        {
            await RestartServersAsync();
        }
    }

    private async Task RestartServersAsync()
    {
        if (_busy)
        {
            return;
        }

        _busy = true;
        try
        {
            await App.Instance.Servers.StopAllAsync();
            var result = await App.Instance.Servers.StartEnabledAsync(RuntimeSettings.FromSettings(App.Instance.Settings.Current));
            if (result.Errors.Count > 0)
            {
                ShowStatus(InfoBarSeverity.Error, "No se pudo reiniciar todo", string.Join(Environment.NewLine, result.Errors));
            }
            else
            {
                ShowStatus(InfoBarSeverity.Success, "Servidores reiniciados", "Los usuarios y permisos ya están activos.");
            }
        }
        catch (Exception ex)
        {
            ShowStatus(InfoBarSeverity.Error, "Error al reiniciar", ex.Message);
        }
        finally
        {
            _busy = false;
        }
    }

    private async void OnBrowseRootClick(object sender, RoutedEventArgs e)
    {
        try
        {
            var picker = new FolderPicker();
            picker.FileTypeFilter.Add("*");
            picker.SuggestedStartLocation = PickerLocationId.ComputerFolder;
            var window = App.Instance.MainWindow;
            if (window is not null)
            {
                InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(window));
            }

            var folder = await picker.PickSingleFolderAsync();
            if (folder is not null)
            {
                RootFolderBox.Text = folder.Path;
            }
        }
        catch (Exception ex)
        {
            ShowStatus(InfoBarSeverity.Error, "No se pudo elegir la carpeta", ex.Message);
        }
    }

    private void OnGeneratePasswordClick(object sender, RoutedEventArgs e)
    {
        PasswordInput.Password = PasswordGenerator.Create(16);
        ShowStatus(InfoBarSeverity.Success, "Contraseña generada", "Pulsa Guardar usuario para aplicarla.");
    }

    private void OnCopyPasswordClick(object sender, RoutedEventArgs e)
    {
        ClipboardHelper.Copy(PasswordInput.Password);
        ShowStatus(InfoBarSeverity.Success, "Contraseña copiada", "Guárdala en un lugar seguro.");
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
