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
        var publicAddress = _options.PublicAddress ?? connection.LocalEndPoint.Address;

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
}
