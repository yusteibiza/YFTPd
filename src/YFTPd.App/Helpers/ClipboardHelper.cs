using Windows.ApplicationModel.DataTransfer;

namespace YFTPd.App.Helpers;

public static class ClipboardHelper
{
    public static void Copy(string text)
    {
        try
        {
            var package = new DataPackage();
            package.SetText(text);
            Clipboard.SetContent(package);
        }
        catch (Exception ex)
        {
            App.Instance.Logs.Warn("Interfaz", "No se pudo copiar al portapapeles: " + ex.Message);
        }
    }
}
