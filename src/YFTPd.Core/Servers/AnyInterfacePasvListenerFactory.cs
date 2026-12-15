using System.Net;
using System.Net.Sockets;
using FubarDev.FtpServer;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace YFTPd.Core.Servers;

/// <summary>
/// Abre el canal pasivo en todas las interfaces, no solo en la IP local por
/// la que entró la conexión de control. En equipos con LAN, VPN o adaptadores
/// virtuales, el router puede reenviar los puertos pasivos a otra de esas IPs.
/// </summary>
public sealed class AnyInterfacePasvListenerFactory : IPasvListenerFactory
{
    private readonly SimplePasvOptions _options;
    private readonly ILogger<AnyInterfacePasvListenerFactory>? _log;

    public AnyInterfacePasvListenerFactory(
        IOptions<SimplePasvOptions> options,
        ILogger<AnyInterfacePasvListenerFactory>? logger = null)
    {
        _options = options.Value;
        _log = logger;
    }

    public Task<IPasvListener> CreateTcpListenerAsync(
        IFtpConnection connection,
        AddressFamily? addressFamily = null,
        int port = 0,
        CancellationToken cancellationToken = default)
    {
        var minPort = _options.PasvMinPort.GetValueOrDefault();
        if (minPort > 0 && minPort < 1024)
        {
            minPort = 1024;
        }

        var maxPort = Math.Max(_options.PasvMaxPort.GetValueOrDefault(), minPort);
        var hasRange = minPort > 0 && maxPort >= minPort;
        var publicAddress = connection.LocalEndPoint.Address;

        // Solo se anuncia la dirección pública a clientes que llegan desde
        // fuera. Los clientes de la misma red reciben la IP local, que es la
        // que pueden alcanzar sin depender del NAT del router.
        if (_options.PublicAddress is not null &&
            !IsPrivateOrLoopback(connection.RemoteEndPoint.Address))
        {
            publicAddress = _options.PublicAddress;
        }

        if (port > 0 || !hasRange)
        {
            var listener = new PasvListener(IPAddress.Any, port, publicAddress);
            _log?.LogInformation(
                "FTP pasivo: escuchando en 0.0.0.0:{Port}; anunciado como {Address}.",
                listener.PasvEndPoint.Port,
                listener.PasvEndPoint.Address);
            return Task.FromResult<IPasvListener>(listener);
        }

        // Dos pasadas sobre el rango: la segunda solo tiene sentido si otra
        // transferencia acaba de ocupar algún puerto mientras se intentaba.
        for (var attempt = 0; attempt < 2; attempt++)
        {
            foreach (var candidate in Enumerable.Range(minPort, maxPort - minPort + 1).OrderBy(_ => Random.Shared.Next()))
            {
                cancellationToken.ThrowIfCancellationRequested();

                try
                {
                    var listener = new PasvListener(IPAddress.Any, candidate, publicAddress);
                    _log?.LogInformation(
                        "FTP pasivo: escuchando en 0.0.0.0:{Port}; anunciado como {Address}.",
                        candidate,
                        publicAddress);
                    return Task.FromResult<IPasvListener>(listener);
                }
                catch (SocketException ex) when (ex.SocketErrorCode == SocketError.AddressAlreadyInUse)
                {
                    // Prueba el siguiente puerto del rango.
                }
            }
        }

        _log?.LogWarning("No hay puertos pasivos libres en el rango {Min}-{Max}.", minPort, maxPort);
        throw new SocketException((int)SocketError.AddressAlreadyInUse);
    }

    private static bool IsPrivateOrLoopback(IPAddress address)
    {
        if (IPAddress.IsLoopback(address))
        {
            return true;
        }

        if (address.AddressFamily != AddressFamily.InterNetwork)
        {
            return false;
        }

        var bytes = address.GetAddressBytes();
        return bytes[0] == 10 ||
            (bytes[0] == 172 && bytes[1] is >= 16 and <= 31) ||
            (bytes[0] == 192 && bytes[1] == 168) ||
            (bytes[0] == 100 && bytes[1] is >= 64 and <= 127) ||
            (bytes[0] == 169 && bytes[1] == 254);
    }
}
