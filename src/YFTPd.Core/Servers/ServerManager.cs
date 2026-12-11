using FubarDev.FtpServer;
using FubarDev.FtpServer.AccountManagement;
using FubarDev.FtpServer.FileSystem;
using FubarDev.FtpServer.FileSystem.DotNet;
using FxSsh;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using SFTPServer.Services;
using YFTPd.Core.Models;
using YFTPd.Core.Services;
using YFTPd.Core.Validation;

namespace YFTPd.Core.Servers;

public sealed record StartResult(bool FtpStarted, bool SftpStarted, IReadOnlyList<string> Errors)
{
    public bool Success => Errors.Count == 0;
}

/// <summary>
/// Orquesta el ciclo de vida de los dos servidores. Todas las operaciones se serializan
/// para que iniciar/detener desde la UI nunca deje estados a medias.
/// </summary>
public sealed class ServerManager : IAsyncDisposable
{
    private readonly LogService _log;
    private readonly string _hostKeysDirectory;
    private readonly SemaphoreSlim _gate = new(1, 1);

    private ServiceProvider? _ftpServices;
    private IFtpServerHost? _ftpHost;
    private IFtpServer? _ftpServer;

    private SftpServer? _sftpServer;
    private CancellationTokenSource? _sftpCts;
    private SftpConsoleWriter? _sftpWriter;
    private TextWriter? _originalConsoleOut;

    private ServerStatus _ftpStatus = ServerStatus.Stopped;
    private ServerStatus _sftpStatus = ServerStatus.Stopped;

    public ServerManager(LogService log, string hostKeysDirectory)
    {
        _log = log;
        _hostKeysDirectory = hostKeysDirectory;
        Directory.CreateDirectory(_hostKeysDirectory);
    }

    public event Action? StatusChanged;

    public ServerStatus FtpStatus => _ftpStatus;

    public ServerStatus SftpStatus => _sftpStatus;

    public bool AnyRunning => _ftpStatus.IsRunning || _sftpStatus.IsRunning;

    public async Task<StartResult> StartEnabledAsync(RuntimeSettings settings, CancellationToken cancellationToken = default)
    {
        var errors = new List<string>();
        var ftpStarted = false;
        var sftpStarted = false;

        if (settings.FtpEnabled)
        {
            try
            {
                await StartFtpAsync(settings, cancellationToken).ConfigureAwait(false);
                ftpStarted = true;
            }
            catch (Exception ex)
            {
                errors.Add(ex.Message);
                _log.Error("FTP", ex.Message);
            }
        }

        if (settings.SftpEnabled)
        {
            try
            {
                await StartSftpAsync(settings, cancellationToken).ConfigureAwait(false);
                sftpStarted = true;
            }
            catch (Exception ex)
            {
                errors.Add(ex.Message);
                _log.Error("SFTP", ex.Message);
            }
        }

        if (!settings.FtpEnabled)
        {
            _log.Info("FTP", "Servidor FTP desactivado en la configuración.");
        }

        if (!settings.SftpEnabled)
        {
            _log.Info("SFTP", "Servidor SFTP desactivado en la configuración.");
        }

        return new StartResult(ftpStarted, sftpStarted, errors);
    }

    public async Task StartFtpAsync(RuntimeSettings settings, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        ServiceProvider? services = null;
        try
        {
            if (_ftpStatus.IsRunning)
            {
                return;
            }

            _log.Info("FTP", $"Iniciando servidor FTP en el puerto {settings.FtpPort}…");

            var collection = new ServiceCollection();
            collection.AddLogging(builder =>
            {
                builder.ClearProviders();
                builder.SetMinimumLevel(Microsoft.Extensions.Logging.LogLevel.Information);
                builder.AddProvider(new LogServiceLoggerProvider(_log));
            });
            collection.Configure<FtpServerOptions>(options =>
            {
                options.ServerAddress = "0.0.0.0";
                options.Port = settings.FtpPort;
                options.MaxActiveConnections = settings.FtpMaxConnections;
            });
            collection.Configure<DotNetFileSystemOptions>(options =>
            {
                options.RootPath = settings.RootFolder;
                options.AllowNonEmptyDirectoryDelete = false;
            });
            collection.Configure<SimplePasvOptions>(options =>
            {
                options.PasvMinPort = settings.FtpPassivePortStart;
                options.PasvMaxPort = settings.FtpPassivePortEnd;
            });
            collection.AddFtpServer(builder => builder.UseDotNetFileSystem());
            collection.RemoveAll<IMembershipProvider>();
            collection.AddSingleton<IMembershipProvider>(
                new SharedAccountMembershipProvider(settings.Username, settings.Password));

            if (settings.ReadOnly)
            {
                collection.RemoveAll<IFileSystemClassFactory>();
                collection.AddSingleton<IFileSystemClassFactory>(sp =>
                    new ReadOnlyFileSystemFactory(
                        ActivatorUtilities.CreateInstance<DotNetFileSystemProvider>(sp)));
            }

            services = collection.BuildServiceProvider();
            var host = services.GetRequiredService<IFtpServerHost>();
            await host.StartAsync(CancellationToken.None).ConfigureAwait(false);

            var server = services.GetRequiredService<IFtpServer>();
            await WaitUntilAsync(() => server.Ready, TimeSpan.FromSeconds(4), cancellationToken).ConfigureAwait(false);

            _ftpServices = services;
            _ftpHost = host;
            _ftpServer = server;
            services = null;

            _ftpStatus = new ServerStatus(true, DateTimeOffset.Now, null);
            NotifyStatus();
            _log.Info("FTP", $"Servidor FTP escuchando en 0.0.0.0:{settings.FtpPort}.");
            _log.Info("FTP", $"Modo: {(settings.ReadOnly ? "solo lectura" : "lectura y escritura")} · raíz: {settings.RootFolder}");
        }
        catch (Exception ex)
        {
            _ftpStatus = new ServerStatus(false, null, ex.Message);
            NotifyStatus();
            throw new InvalidOperationException($"No se pudo iniciar el servidor FTP: {ex.Message}", ex);
        }
        finally
        {
            services?.Dispose();
            _gate.Release();
        }
    }

    public async Task StopFtpAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            var host = _ftpHost;
            var services = _ftpServices;
            _ftpHost = null;
            _ftpServices = null;
            _ftpServer = null;

            if (host is not null)
            {
                try
                {
                    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
                    await host.StopAsync(timeout.Token).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    _log.Warn("FTP", "El servidor FTP tardó en detenerse: " + ex.Message);
                }
            }

            try
            {
                services?.Dispose();
            }
            catch
            {
                // Ignorado a propósito al apagar.
            }

            if (_ftpStatus.IsRunning)
            {
                _log.Info("FTP", "Servidor FTP detenido.");
            }

            _ftpStatus = ServerStatus.Stopped;
            NotifyStatus();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task StartSftpAsync(RuntimeSettings settings, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_sftpStatus.IsRunning)
            {
                return;
            }

            if (!NetworkUtilities.IsPortAvailable(settings.SftpPort))
            {
                throw new InvalidOperationException($"El puerto {settings.SftpPort} ya está ocupado por otro programa.");
            }

            _log.Info("SFTP", $"Iniciando servidor SFTP en el puerto {settings.SftpPort}…");

            var rsaKey = EnsureHostKey("rsa-hostkey.pem", () => KeyGenerator.GenerateRsaKeyPem(2048));
            var ecdsaKey = EnsureHostKey("ecdsa-hostkey.pem", () => KeyGenerator.GenerateECDsaKeyPem("nistp256"));

            var configuration = new SftpServerConfiguration
            {
                ListenAddress = "0.0.0.0",
                Port = settings.SftpPort,
                RootDirectory = settings.RootFolder,
                MaxConnections = settings.SftpMaxConnections,
                EnableLogging = true,
                EnableAuditLog = false,
                AuditLogPath = Path.Combine(_hostKeysDirectory, "sftp-audit.log"),
                ConnectionTimeoutSeconds = settings.SftpIdleTimeoutSeconds,
                ServerBanner = "SSH-2.0-YFTPd_1.0",
                RsaHostKey = rsaKey,
                EcdsaP256HostKey = ecdsaKey,
            };

            Directory.CreateDirectory(settings.RootFolder);
            var users = new UserManager();
            users.AddOrUpdateUser(new UserAccount(settings.Username, settings.Password, settings.RootFolder)
            {
                IsEnabled = true,
                CanDownload = true,
                CanUpload = !settings.ReadOnly,
                CanDelete = !settings.ReadOnly,
                CanCreateDirectory = !settings.ReadOnly,
            });

            var server = new SftpServer(configuration, users);
            var cts = new CancellationTokenSource();

            _originalConsoleOut = Console.Out;

            server.Start(cts.Token);
            SftpAuthGuard.Install(server, users);

            var listening = await NetworkUtilities
                .WaitForTcpAsync("127.0.0.1", settings.SftpPort, TimeSpan.FromSeconds(5), cancellationToken)
                .ConfigureAwait(false);

            if (!listening)
            {
                try
                {
                    server.Stop();
                }
                catch
                {
                    // Ignorado.
                }

                cts.Cancel();
                cts.Dispose();
                RestoreConsole();
                throw new InvalidOperationException($"El servidor SFTP no respondió en el puerto {settings.SftpPort}.");
            }

            // La comprobación de arranque abre y cierra una conexión. Empezamos a
            // capturar el registro después para no ensuciar la página con esa traza.
            _sftpWriter = new SftpConsoleWriter(_log);
            Console.SetOut(_sftpWriter);

            _sftpServer = server;
            _sftpCts = cts;
            _sftpStatus = new ServerStatus(true, DateTimeOffset.Now, null);
            NotifyStatus();
            _log.Info("SFTP", $"Servidor SFTP escuchando en 0.0.0.0:{settings.SftpPort}.");
            _log.Info("SFTP", $"Modo: {(settings.ReadOnly ? "solo lectura" : "lectura y escritura")} · raíz: {settings.RootFolder}");
        }
        catch (Exception ex)
        {
            RestoreConsole();
            _sftpStatus = new ServerStatus(false, null, ex.Message);
            NotifyStatus();
            throw new InvalidOperationException($"No se pudo iniciar el servidor SFTP: {ex.Message}", ex);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task StopSftpAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            var server = _sftpServer;
            var cts = _sftpCts;
            _sftpServer = null;
            _sftpCts = null;

            if (server is not null)
            {
                try
                {
                    server.Stop();
                }
                catch (Exception ex)
                {
                    _log.Warn("SFTP", "No se pudo detener el servidor SFTP: " + ex.Message);
                }
            }

            try
            {
                cts?.Cancel();
            }
            catch
            {
                // Ignorado.
            }

            cts?.Dispose();
            RestoreConsole();

            if (_sftpStatus.IsRunning)
            {
                _log.Info("SFTP", "Servidor SFTP detenido.");
            }

            _sftpStatus = ServerStatus.Stopped;
            NotifyStatus();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task StopAllAsync()
    {
        await StopFtpAsync().ConfigureAwait(false);
        await StopSftpAsync().ConfigureAwait(false);
    }

    public async Task RestartAsync(RuntimeSettings settings, CancellationToken cancellationToken = default)
    {
        await StopAllAsync().ConfigureAwait(false);
        await StartEnabledAsync(settings, cancellationToken).ConfigureAwait(false);
    }

    public ServerSnapshot GetSnapshot()
    {
        long ftpActive = 0;
        long ftpTotal = 0;
        var sftpActive = 0;

        try
        {
            var stats = _ftpServer?.Statistics;
            if (stats is not null)
            {
                ftpActive = stats.ActiveConnections;
                ftpTotal = stats.TotalConnections;
            }
        }
        catch
        {
            // El servidor puede estar apagándose.
        }

        try
        {
            sftpActive = _sftpServer?.ActiveConnections ?? 0;
        }
        catch
        {
            // Ignorado.
        }

        return new ServerSnapshot(_ftpStatus, _sftpStatus, ftpActive, ftpTotal, sftpActive);
    }

    public async ValueTask DisposeAsync()
    {
        await StopAllAsync().ConfigureAwait(false);
        _gate.Dispose();
    }

    private string EnsureHostKey(string fileName, Func<string> generator)
    {
        var path = Path.Combine(_hostKeysDirectory, fileName);
        if (File.Exists(path))
        {
            var existing = File.ReadAllText(path);
            if (existing.Length > 100)
            {
                return existing;
            }
        }

        var key = generator();
        File.WriteAllText(path, key);
        try
        {
            File.SetAttributes(path, File.GetAttributes(path) | FileAttributes.Hidden);
        }
        catch
        {
            // No es crítico.
        }

        _log.Info("SFTP", $"Se generó una clave de host nueva: {fileName}");
        return key;
    }

    private void RestoreConsole()
    {
        if (_originalConsoleOut is not null)
        {
            try
            {
                Console.SetOut(_originalConsoleOut);
            }
            catch
            {
                // Ignorado.
            }
        }

        _originalConsoleOut = null;
        _sftpWriter = null;
    }

    private void NotifyStatus()
    {
        try
        {
            StatusChanged?.Invoke();
        }
        catch
        {
            // La UI no debe tumbar el servidor.
        }
    }

    private static async Task WaitUntilAsync(Func<bool> condition, TimeSpan timeout, CancellationToken cancellationToken)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (condition())
            {
                return;
            }

            await Task.Delay(100, cancellationToken).ConfigureAwait(false);
        }

        if (!condition())
        {
            throw new TimeoutException("El servidor no quedó listo a tiempo.");
        }
    }
}
