using System.Reflection;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using YFTPd.App.Controls;
using YFTPd.Core.Services;

namespace YFTPd.App.Services;

/// <summary>
/// Traduce los textos de la interfaz a los seis idiomas soportados sin recrear
/// la ventana: recorre el árbol visual y sustituye las cadenas conocidas.
/// </summary>
public sealed class LocalizationService
{
    private static readonly Dictionary<string, string> CultureNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["es"] = "es-ES",
        ["en"] = "en-US",
        ["ca"] = "ca-ES",
        ["fr"] = "fr-FR",
        ["it"] = "it-IT",
        ["pt"] = "pt-PT",
    };

    private readonly SettingsService _settings;
    private readonly Dictionary<string, Dictionary<string, string>> _translations = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Dictionary<string, string>> _reverse = new(StringComparer.OrdinalIgnoreCase);

    public LocalizationService(SettingsService settings)
    {
        _settings = settings;
        LoadTranslations();
    }

    public IReadOnlyList<(string Code, string Name)> Languages { get; } = new[]
    {
        ("es", "Español"),
        ("en", "English"),
        ("ca", "Català"),
        ("fr", "Français"),
        ("it", "Italiano"),
        ("pt", "Português"),
    };

    public string CurrentLanguage => Normalize(_settings.Current.Appearance.Language);

    public void ApplyCulture()
    {
        var cultureName = CultureNames[CurrentLanguage];
        try
        {
            var culture = new System.Globalization.CultureInfo(cultureName);
            System.Globalization.CultureInfo.DefaultThreadCurrentCulture = culture;
            System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = culture;
            System.Threading.Thread.CurrentThread.CurrentCulture = culture;
            System.Threading.Thread.CurrentThread.CurrentUICulture = culture;
        }
        catch
        {
            // Si una cultura no está disponible, se mantiene la del sistema.
        }

        try
        {
            Windows.Globalization.ApplicationLanguages.PrimaryLanguageOverride = cultureName;
        }
        catch
        {
            // Es opcional: la traducción propia no depende de este ajuste.
        }
    }

    public void SetLanguage(string code)
    {
        code = Normalize(code);
        _settings.Current.Appearance.Language = code;
        _settings.Save(_settings.Current);
        ApplyCulture();
    }

    public string Translate(string? source)
    {
        if (string.IsNullOrEmpty(source))
        {
            return string.Empty;
        }

        var language = CurrentLanguage;
        if (language == "es")
        {
            return source;
        }

        if (!_translations.TryGetValue(language, out var map))
        {
            return source;
        }

        if (map.TryGetValue(source, out var translated) && !string.IsNullOrWhiteSpace(translated))
        {
            return translated;
        }

        // Permite cambiar de idioma otra vez aunque el control ya muestre una
        // traducción: busca la cadena original y vuelve a traducirla.
        if (_reverse.TryGetValue(language, out var reverse) &&
            reverse.TryGetValue(source, out var original) &&
            map.TryGetValue(original, out translated) &&
            !string.IsNullOrWhiteSpace(translated))
        {
            return translated;
        }

        return source;
    }

    public void Apply(DependencyObject root)
    {
        if (root is null)
        {
            return;
        }

        try
        {
            ApplyToElement(root);
            var count = VisualTreeHelper.GetChildrenCount(root);
            for (var i = 0; i < count; i++)
            {
                Apply(VisualTreeHelper.GetChild(root, i));
            }
        }
        catch
        {
            // Algunos elementos (popups, sombras) no exponen un árbol visual.
        }
    }

    private void ApplyToElement(DependencyObject element)
    {
        switch (element)
        {
            case TextBlock textBlock:
                textBlock.Text = Translate(textBlock.Text);
                break;

            case HelpButton helpButton:
                helpButton.HelpTitle = Translate(helpButton.HelpTitle);
                helpButton.HelpText = Translate(helpButton.HelpText);
                break;

            case Button button when button.Content is string buttonText:
                button.Content = Translate(buttonText);
                break;

            case NavigationViewItem navigationItem when navigationItem.Content is string navigationText:
                navigationItem.Content = Translate(navigationText);
                break;

            case ComboBoxItem comboItem when comboItem.Content is string comboText:
                comboItem.Content = Translate(comboText);
                break;

            case CheckBox checkBox when checkBox.Content is string checkText:
                checkBox.Content = Translate(checkText);
                break;

            case RadioButton radioButton when radioButton.Content is string radioText:
                radioButton.Content = Translate(radioText);
                break;

            case ToggleSwitch toggle:
                if (toggle.OnContent is string onText)
                {
                    toggle.OnContent = Translate(onText);
                }

                if (toggle.OffContent is string offText)
                {
                    toggle.OffContent = Translate(offText);
                }

                if (toggle.Header is string headerText)
                {
                    toggle.Header = Translate(headerText);
                }

                break;

            case TextBox textBox:
                textBox.PlaceholderText = Translate(textBox.PlaceholderText);
                if (textBox.Header is string textHeader)
                {
                    textBox.Header = Translate(textHeader);
                }

                break;

            case PasswordBox passwordBox:
                passwordBox.PlaceholderText = Translate(passwordBox.PlaceholderText);
                if (passwordBox.Header is string passwordHeader)
                {
                    passwordBox.Header = Translate(passwordHeader);
                }

                break;

            case InfoBar infoBar:
                infoBar.Title = Translate(infoBar.Title);
                infoBar.Message = Translate(infoBar.Message);
                break;
        }

        if (ToolTipService.GetToolTip(element) is string toolTip)
        {
            ToolTipService.SetToolTip(element, Translate(toolTip));
        }
    }

    private void LoadTranslations()
    {
        try
        {
            var assembly = Assembly.GetExecutingAssembly();
            var resourceName = assembly.GetManifestResourceNames()
                .FirstOrDefault(name => name.EndsWith("Localization.translations.json", StringComparison.Ordinal));

            if (resourceName is null)
            {
                return;
            }

            using var stream = assembly.GetManifestResourceStream(resourceName);
            if (stream is null)
            {
                return;
            }

            var data = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(stream);
            if (data is null)
            {
                return;
            }

            foreach (var pair in data)
            {
                _translations[pair.Key] = pair.Value;
                _reverse[pair.Key] = pair.Value
                    .GroupBy(entry => entry.Value, StringComparer.Ordinal)
                    .ToDictionary(group => group.Key, group => group.First().Key, StringComparer.Ordinal);
            }
        }
        catch
        {
            // Sin traducciones, la aplicación sigue funcionando en español.
        }
    }

    private static string Normalize(string? code)
    {
        return code is "en" or "ca" or "fr" or "it" or "pt" or "es" ? code : "es";
    }
}
