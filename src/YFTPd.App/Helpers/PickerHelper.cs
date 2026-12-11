using Microsoft.UI.Xaml;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace YFTPd.App.Helpers;

public static class PickerHelper
{
    public static async Task<string?> PickFolderAsync(Window? window)
    {
        if (window is null)
        {
            return null;
        }

        try
        {
            var picker = new FolderPicker
            {
                SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
            };
            picker.FileTypeFilter.Add("*");
            InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(window));

            var folder = await picker.PickSingleFolderAsync();
            return folder?.Path;
        }
        catch (Exception ex)
        {
            App.Instance.Logs.Warn("Interfaz", "No se pudo abrir el selector de carpetas: " + ex.Message);
            return null;
        }
    }

    public static async Task<string?> PickSaveTextFileAsync(Window? window, string suggestedName)
    {
        if (window is null)
        {
            return null;
        }

        try
        {
            var picker = new FileSavePicker
            {
                SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
                SuggestedFileName = suggestedName,
            };
            picker.FileTypeChoices.Add("Archivo de texto", new List<string> { ".txt" });
            InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(window));

            var file = await picker.PickSaveFileAsync();
            return file?.Path;
        }
        catch (Exception ex)
        {
            App.Instance.Logs.Warn("Interfaz", "No se pudo abrir el selector de archivos: " + ex.Message);
            return null;
        }
    }
}
