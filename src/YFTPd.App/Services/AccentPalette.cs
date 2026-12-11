using Windows.UI;

namespace YFTPd.App.Services;

public sealed record AccentOption(string Key, string Name, Color Light, Color Dark)
{
    public Color ForDarkTheme(bool isDark) => isDark ? Dark : Light;
}

public static class AccentPalette
{
    public static IReadOnlyList<AccentOption> All { get; } = new[]
    {
        new AccentOption("Blue", "Azul", Rgb(0x25, 0x63, 0xEB), Rgb(0x60, 0xA5, 0xFA)),
        new AccentOption("Teal", "Turquesa", Rgb(0x0F, 0x76, 0x6E), Rgb(0x2D, 0xD4, 0xBF)),
        new AccentOption("Green", "Verde", Rgb(0x15, 0x80, 0x3D), Rgb(0x4A, 0xDE, 0x80)),
        new AccentOption("Purple", "Morado", Rgb(0x6D, 0x28, 0xD9), Rgb(0xA7, 0x8B, 0xFA)),
        new AccentOption("Pink", "Rosa", Rgb(0xBE, 0x18, 0x5D), Rgb(0xF4, 0x72, 0xB6)),
        new AccentOption("Orange", "Naranja", Rgb(0xC2, 0x41, 0x0C), Rgb(0xFB, 0x92, 0x3C)),
        new AccentOption("Red", "Rojo", Rgb(0xB9, 0x1C, 0x1C), Rgb(0xF8, 0x71, 0x71)),
        new AccentOption("Slate", "Grafito", Rgb(0x47, 0x55, 0x69), Rgb(0x94, 0xA3, 0xB8)),
    };

    public static AccentOption Get(string? key)
    {
        return All.FirstOrDefault(a => string.Equals(a.Key, key, StringComparison.OrdinalIgnoreCase)) ?? All[0];
    }

    public static Color ContrastForeground(Color color)
    {
        static double Channel(byte value)
        {
            var c = value / 255.0;
            return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        var luminance = 0.2126 * Channel(color.R) + 0.7152 * Channel(color.G) + 0.0722 * Channel(color.B);
        return luminance > 0.48 ? Color.FromArgb(255, 15, 23, 42) : Color.FromArgb(255, 255, 255, 255);
    }

    private static Color Rgb(byte r, byte g, byte b) => Color.FromArgb(255, r, g, b);
}
