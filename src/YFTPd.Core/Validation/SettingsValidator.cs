using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using YFTPd.Core.Models;

namespace YFTPd.Core.Validation;

public static partial class SettingsValidator
{
    [GeneratedRegex("^[A-Za-z0-9._-]{1,32}$", RegexOptions.CultureInvariant)]
    private static partial Regex UsernameRegex();

    public static ValidationResult Validate(AppSettings settings)
    {
        var result = new ValidationResult();
        var users = settings.Users.Count > 0
            ? settings.Users
            : new List<UserAccountSettings>
            {
                new()
                {
                    Username = settings.Username,
                    Password = settings.Password,
                    RootFolder = settings.RootFolder,
                    ReadOnly = settings.ReadOnly,
                },
            };

        if (users.All(user => !user.Enabled))
        {
            result.Error("Users", "Debe haber al menos un usuario habilitado.");
        }

        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var user in users.Where(user => user.Enabled))
        {
            if (!UsernameRegex().IsMatch(user.Username ?? string.Empty))
            {
                result.Error("Username", "Cada usuario debe tener entre 1 y 32 caracteres: letras, números, punto, guion o guion bajo.");
            }
            else if (!names.Add(user.Username))
            {
                result.Error("Username", $"El usuario '{user.Username}' está repetido. Usa nombres distintos.");
            }

            if ((user.Password ?? string.Empty).Length < 8)
            {
                result.Error("Password", $"La contraseña de '{user.Username}' debe tener al menos 8 caracteres.");
            }

            if (string.IsNullOrWhiteSpace(user.RootFolder))
            {
                result.Error("RootFolder", $"Elige una carpeta raíz para '{user.Username}'.");
                continue;
            }

            try
            {
                var full = Path.GetFullPath(user.RootFolder);
                if (!Directory.Exists(full))
                {
                    result.Warning("RootFolder", $"La carpeta raíz de '{user.Username}' todavía no existe. Se creará al guardar.");
                }
                else if (!user.ReadOnly && !CanWrite(full))
                {
                    result.Warning("RootFolder", $"No hay permisos de escritura en la carpeta raíz de '{user.Username}'. Puedes guardar el usuario, pero los servidores no podrán usarla hasta corregirlo.");
                }
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
            {
                result.Error("RootFolder", $"La ruta de la carpeta raíz de '{user.Username}' no es válida.");
            }
        }

        ValidatePort(result, "FTP", settings.Ftp.Enabled, settings.Ftp.Port);
        ValidatePort(result, "SFTP", settings.Sftp.Enabled, settings.Sftp.Port);

        if (settings.Ftp.Enabled && settings.Sftp.Enabled && settings.Ftp.Port == settings.Sftp.Port)
        {
            result.Error("Ports", "FTP y SFTP no pueden usar el mismo puerto.");
        }

        if (settings.Ftp.Enabled)
        {
            ValidatePassiveRange(result, settings);
            ValidatePublicAddress(result, settings);
        }

        if (settings.Ftp.MaxConnections is < 1 or > 200)
        {
            result.Error("FtpMaxConnections", "El máximo de conexiones FTP debe estar entre 1 y 200.");
        }

        if (settings.Sftp.MaxConnections is < 1 or > 200)
        {
            result.Error("SftpMaxConnections", "El máximo de conexiones SFTP debe estar entre 1 y 200.");
        }

        if (settings.Sftp.IdleTimeoutSeconds is < 30 or > 86400)
        {
            result.Error("SftpTimeout", "El tiempo de espera SFTP debe estar entre 30 y 86400 segundos.");
        }

        if (!settings.Ftp.Enabled && !settings.Sftp.Enabled)
        {
            result.Warning("Enabled", "Los dos protocolos están desactivados. El servidor no aceptará conexiones.");
        }

        return result;
    }

    public static void ValidateForStart(RuntimeSettings settings, ValidationResult result)
    {
        var users = settings.EffectiveUsers;
        if (users.Count == 0)
        {
            result.Error("Account", "No hay ningún usuario habilitado. Añade uno en Cuenta y permisos.");
        }

        foreach (var user in users)
        {
            if (string.IsNullOrWhiteSpace(user.Username) || user.Password.Length < 8)
            {
                result.Error("Account", $"La cuenta '{user.Username}' no es válida. Revisa usuario y contraseña.");
            }

            if (!Directory.Exists(user.RootFolder))
            {
                result.Error("RootFolder", $"La carpeta raíz de '{user.Username}' no existe.");
            }
            else if (!user.ReadOnly && !CanWrite(user.RootFolder))
            {
                result.Error("RootFolder", $"No hay permisos de escritura en la carpeta raíz de '{user.Username}'.");
            }
        }

        if (settings.FtpEnabled)
        {
            if (!NetworkUtilities.IsPortAvailable(settings.FtpPort))
            {
                result.Error("FtpPort", $"El puerto {settings.FtpPort} ya está ocupado por otro programa.");
            }

            if (!NetworkUtilities.IsPortRangeAvailable(settings.FtpPassivePortStart, settings.FtpPassivePortEnd))
            {
                result.Warning("Passive", "Algún puerto pasivo podría estar ocupado. El FTP podría fallar en modo pasivo.");
            }
        }

        if (settings.SftpEnabled && !NetworkUtilities.IsPortAvailable(settings.SftpPort))
        {
            result.Error("SftpPort", $"El puerto {settings.SftpPort} ya está ocupado por otro programa.");
        }
    }

    private static void ValidatePort(ValidationResult result, string name, bool enabled, int port)
    {
        if (!enabled)
        {
            return;
        }

        if (port is < 1 or > 65535)
        {
            result.Error($"{name}Port", $"El puerto {name} debe estar entre 1 y 65535.");
        }
        else if (port < 1024)
        {
            result.Warning($"{name}Port", $"El puerto {port} es menor que 1024 y puede requerir permisos de administrador.");
        }
    }

    private static void ValidatePublicAddress(ValidationResult result, AppSettings settings)
    {
        var text = settings.Ftp.PublicAddress.Trim();
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        if (IPAddress.TryParse(text, out var address))
        {
            if (address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(address))
            {
                result.Error("FtpPublicAddress", "La dirección pública FTP debe ser una IPv4 pública o un nombre DDNS.");
            }

            return;
        }

        if (Uri.CheckHostName(text) != UriHostNameType.Dns)
        {
            result.Error("FtpPublicAddress", "La dirección pública FTP no es una IP ni un nombre válido.");
        }
    }

    private static void ValidatePassiveRange(ValidationResult result, AppSettings settings)
    {
        var start = settings.Ftp.PassivePortStart;
        var end = settings.Ftp.PassivePortEnd;

        if (start is < 1 or > 65535 || end is < 1 or > 65535)
        {
            result.Error("Passive", "Los puertos pasivos deben estar entre 1 y 65535.");
            return;
        }

        if (start >= end)
        {
            result.Error("Passive", "El puerto pasivo inicial debe ser menor que el final.");
            return;
        }

        if (end - start < 9)
        {
            result.Warning("Passive", "Se recomiendan al menos 10 puertos pasivos para varias conexiones a la vez.");
        }

        if (settings.Ftp.Port >= start && settings.Ftp.Port <= end)
        {
            result.Error("Passive", "El rango pasivo no puede incluir el puerto de control FTP.");
        }

        if (settings.Sftp.Enabled && settings.Sftp.Port >= start && settings.Sftp.Port <= end)
        {
            result.Error("Passive", "El rango pasivo no puede incluir el puerto SFTP.");
        }
    }

    private static bool CanWrite(string path)
    {
        try
        {
            var probe = Path.Combine(path, $".yftpd-write-test-{Guid.NewGuid():N}.tmp");
            using (var stream = new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose))
            {
                stream.WriteByte(0);
            }

            return true;
        }
        catch
        {
            return false;
        }
    }
}

public static class NetworkUtilities
{
    public static IReadOnlyList<string> GetLanIPv4Addresses()
    {
        try
        {
            var candidates = new List<(string Address, int Score)>();
            var fallback = new List<string>();

            foreach (var network in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (network.OperationalStatus != OperationalStatus.Up)
                {
                    continue;
                }

                if (network.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
                {
                    continue;
                }

                var properties = network.GetIPProperties();
                var hasGateway = properties.GatewayAddresses.Any(gateway =>
                    gateway.Address.AddressFamily == AddressFamily.InterNetwork &&
                    !IPAddress.Any.Equals(gateway.Address));
                var isVpn = IsVpnInterface(network);

                foreach (var unicast in properties.UnicastAddresses)
                {
                    if (unicast.Address.AddressFamily != AddressFamily.InterNetwork ||
                        IPAddress.IsLoopback(unicast.Address))
                    {
                        continue;
                    }

                    var address = unicast.Address.ToString();

                    // Las VPN punto a punto suelen usar /32; no sirven para
                    // publicar una dirección de la red local.
                    if (unicast.PrefixLength >= 31)
                    {
                        fallback.Add(address);
                        continue;
                    }

                    var score = 0;
                    if (hasGateway)
                    {
                        score += 100;
                    }

                    if (network.NetworkInterfaceType is
                        NetworkInterfaceType.Ethernet or
                        NetworkInterfaceType.GigabitEthernet or
                        NetworkInterfaceType.FastEthernetT or
                        NetworkInterfaceType.FastEthernetFx or
                        NetworkInterfaceType.Wireless80211)
                    {
                        score += 20;
                    }

                    if (unicast.PrefixLength is >= 8 and <= 30)
                    {
                        score += 10;
                    }

                    if (IsPrivate(address))
                    {
                        score += 5;
                    }

                    if (isVpn)
                    {
                        score -= 200;
                    }

                    candidates.Add((address, score));
                }
            }

            var ordered = candidates
                .OrderByDescending(candidate => candidate.Score)
                .ThenBy(candidate => candidate.Address, StringComparer.OrdinalIgnoreCase)
                .Select(candidate => candidate.Address)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (ordered.Count > 0)
            {
                return ordered;
            }

            return fallback
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(address => address, StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }
        catch
        {
            return Array.Empty<string>();
        }
    }

    public static IReadOnlyList<NetworkInterfaceOption> GetNetworkInterfaces()
    {
        try
        {
            var candidates = new List<(NetworkInterfaceOption Option, int Score)>();

            foreach (var network in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (network.OperationalStatus != OperationalStatus.Up ||
                    network.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
                {
                    continue;
                }

                var properties = network.GetIPProperties();
                var hasGateway = properties.GatewayAddresses.Any(gateway =>
                    gateway.Address.AddressFamily == AddressFamily.InterNetwork &&
                    !IPAddress.Any.Equals(gateway.Address));
                var isVpn = IsVpnInterface(network);

                foreach (var unicast in properties.UnicastAddresses)
                {
                    if (unicast.Address.AddressFamily != AddressFamily.InterNetwork ||
                        IPAddress.IsLoopback(unicast.Address))
                    {
                        continue;
                    }

                    var address = unicast.Address.ToString();
                    var score = 0;
                    if (hasGateway)
                    {
                        score += 100;
                    }

                    if (network.NetworkInterfaceType is
                        NetworkInterfaceType.Ethernet or
                        NetworkInterfaceType.GigabitEthernet or
                        NetworkInterfaceType.FastEthernetT or
                        NetworkInterfaceType.FastEthernetFx or
                        NetworkInterfaceType.Wireless80211)
                    {
                        score += 20;
                    }

                    if (unicast.PrefixLength is >= 8 and <= 30)
                    {
                        score += 10;
                    }
                    else if (unicast.PrefixLength >= 31)
                    {
                        score -= 50;
                    }

                    if (IsPrivate(address))
                    {
                        score += 5;
                    }

                    if (isVpn)
                    {
                        score -= 200;
                    }

                    candidates.Add((
                        new NetworkInterfaceOption(
                            network.Id,
                            network.Name,
                            address,
                            IsDefault: false),
                        score));
                }
            }

            var ordered = candidates
                .GroupBy(candidate => candidate.Option.Id, StringComparer.OrdinalIgnoreCase)
                .Select(group => group.OrderByDescending(candidate => candidate.Score).First())
                .OrderByDescending(candidate => candidate.Score)
                .ThenBy(candidate => candidate.Option.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(candidate => candidate.Option.Address, StringComparer.OrdinalIgnoreCase)
                .ToList();

            var result = new List<NetworkInterfaceOption>(ordered.Count);
            for (var index = 0; index < ordered.Count; index++)
            {
                result.Add(ordered[index].Option with { IsDefault = index == 0 });
            }

            return result;
        }
        catch
        {
            return Array.Empty<NetworkInterfaceOption>();
        }
    }

    public static string GetPrimaryLanAddress(string? preferredInterfaceId = null)
    {
        var interfaces = GetNetworkInterfaces();

        if (!string.IsNullOrWhiteSpace(preferredInterfaceId))
        {
            var preferred = interfaces.FirstOrDefault(network =>
                string.Equals(network.Id, preferredInterfaceId, StringComparison.OrdinalIgnoreCase));
            if (preferred is not null)
            {
                return preferred.Address;
            }
        }

        return interfaces.FirstOrDefault()?.Address ?? "127.0.0.1";
    }

    private static bool IsVpnInterface(NetworkInterface network)
    {
        var text = $"{network.Name} {network.Description}".ToLowerInvariant();
        return text.Contains("vpn") ||
            text.Contains("wireguard") ||
            text.Contains("wintun") ||
            text.Contains("openvpn") ||
            text.Contains("tailscale") ||
            text.Contains("zerotier") ||
            text.Contains("anyconnect") ||
            text.Contains("fortinet") ||
            text.Contains("fortissl") ||
            text.Contains("cisco") ||
            text.Contains("wg-");
    }

    public static bool IsPortAvailable(int port)
    {
        TcpListener? listener = null;
        try
        {
            listener = new TcpListener(IPAddress.Any, port);
            listener.Server.ExclusiveAddressUse = true;
            listener.Start();
            return true;
        }
        catch (SocketException)
        {
            return false;
        }
        catch (Exception)
        {
            return false;
        }
        finally
        {
            try
            {
                listener?.Stop();
            }
            catch
            {
                // Ignorado.
            }
        }
    }

    public static bool IsPortRangeAvailable(int start, int end)
    {
        if (start < 1 || end > 65535 || start > end)
        {
            return false;
        }

        // Comprobar una muestra razonable evita tardar demasiado con rangos enormes.
        var step = Math.Max(1, (end - start) / 20);
        for (var port = start; port <= end; port += step)
        {
            if (!IsPortAvailable(port))
            {
                return false;
            }
        }

        return true;
    }

    public static async Task<bool> WaitForTcpAsync(string host, int port, TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        var deadline = DateTime.UtcNow + timeout;

        while (DateTime.UtcNow < deadline)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                using var client = new TcpClient();
                using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeoutCts.CancelAfter(TimeSpan.FromMilliseconds(500));
                await client.ConnectAsync(host, port, timeoutCts.Token).ConfigureAwait(false);
                return true;
            }
            catch
            {
                await Task.Delay(120, cancellationToken).ConfigureAwait(false);
            }
        }

        return false;
    }

    private static bool IsPrivate(string address)
    {
        var parts = address.Split('.');
        if (parts.Length != 4 || !int.TryParse(parts[0], out var first) || !int.TryParse(parts[1], out var second))
        {
            return false;
        }

        return first == 10 || (first == 192 && second == 168) || (first == 172 && second is >= 16 and <= 31);
    }
}

public sealed record NetworkInterfaceOption(string Id, string Name, string Address, bool IsDefault);
