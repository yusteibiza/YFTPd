using System.Security.Cryptography;
using System.Text;

namespace YFTPd.Core.Services;

/// <summary>
/// Protege la contraseña en reposo. En Windows usa DPAPI (solo el usuario actual puede descifrarla).
/// </summary>
public static class SecretProtector
{
    private const string DpapiPrefix = "dpapi:v1:";
    private const string Base64Prefix = "b64:v1:";

    public static string Protect(string plainText)
    {
        if (string.IsNullOrEmpty(plainText))
        {
            return string.Empty;
        }

        var bytes = Encoding.UTF8.GetBytes(plainText);

        if (OperatingSystem.IsWindows())
        {
            var protectedBytes = ProtectedData.Protect(bytes, optionalEntropy: null, DataProtectionScope.CurrentUser);
            return DpapiPrefix + Convert.ToBase64String(protectedBytes);
        }

        // Solo para escenarios de prueba fuera de Windows. La aplicación es Windows-only.
        return Base64Prefix + Convert.ToBase64String(bytes);
    }

    public static bool TryUnprotect(string? stored, out string plainText)
    {
        plainText = string.Empty;

        if (string.IsNullOrWhiteSpace(stored))
        {
            return false;
        }

        try
        {
            if (stored.StartsWith(DpapiPrefix, StringComparison.Ordinal))
            {
                if (!OperatingSystem.IsWindows())
                {
                    return false;
                }

                var protectedBytes = Convert.FromBase64String(stored[DpapiPrefix.Length..]);
                var bytes = ProtectedData.Unprotect(protectedBytes, optionalEntropy: null, DataProtectionScope.CurrentUser);
                plainText = Encoding.UTF8.GetString(bytes);
                return true;
            }

            if (stored.StartsWith(Base64Prefix, StringComparison.Ordinal))
            {
                plainText = Encoding.UTF8.GetString(Convert.FromBase64String(stored[Base64Prefix.Length..]));
                return true;
            }

            // Compatibilidad con una configuración antigua en claro.
            plainText = stored;
            return true;
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException or PlatformNotSupportedException)
        {
            return false;
        }
    }
}
