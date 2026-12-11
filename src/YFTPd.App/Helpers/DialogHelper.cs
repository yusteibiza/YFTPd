using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace YFTPd.App.Helpers;

public static class DialogHelper
{
    public static async Task ShowAsync(string title, string message, string closeText = "Entendido")
    {
        var window = App.Instance.MainWindow;
        if (window?.Content is not FrameworkElement root || root.XamlRoot is null)
        {
            return;
        }

        try
        {
            var dialog = new ContentDialog
            {
                Title = App.Instance.Localization.Translate(title),
                Content = BuildContent(App.Instance.Localization.Translate(message)),
                CloseButtonText = App.Instance.Localization.Translate(closeText),
                DefaultButton = ContentDialogButton.Close,
                XamlRoot = root.XamlRoot,
                RequestedTheme = root.RequestedTheme,
            };

            await dialog.ShowAsync();
        }
        catch (Exception ex)
        {
            App.Instance.Logs.Warn("Interfaz", "No se pudo mostrar el diálogo: " + ex.Message);
        }
    }

    public static async Task<bool> ConfirmAsync(string title, string message, string primaryText = "Continuar", string closeText = "Cancelar")
    {
        var window = App.Instance.MainWindow;
        if (window?.Content is not FrameworkElement root || root.XamlRoot is null)
        {
            return false;
        }

        try
        {
            var dialog = new ContentDialog
            {
                Title = App.Instance.Localization.Translate(title),
                Content = BuildContent(App.Instance.Localization.Translate(message)),
                PrimaryButtonText = App.Instance.Localization.Translate(primaryText),
                CloseButtonText = App.Instance.Localization.Translate(closeText),
                DefaultButton = ContentDialogButton.Close,
                XamlRoot = root.XamlRoot,
                RequestedTheme = root.RequestedTheme,
            };

            return await dialog.ShowAsync() == ContentDialogResult.Primary;
        }
        catch (Exception ex)
        {
            App.Instance.Logs.Warn("Interfaz", "No se pudo mostrar la confirmación: " + ex.Message);
            return false;
        }
    }

    public static async Task ShowErrorAsync(string title, string message)
    {
        await ShowAsync(title, message, "Cerrar");
    }

    private static TextBlock BuildContent(string message)
    {
        return new TextBlock
        {
            Text = message,
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 460,
            IsTextSelectionEnabled = true,
        };
    }
}
