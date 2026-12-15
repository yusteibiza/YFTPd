using FubarDev.FtpServer;
using FubarDev.FtpServer.FileSystem;
using FubarDev.FtpServer.FileSystem.DotNet;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace YFTPd.Core.Servers;

/// <summary>
/// Crea un sistema de archivos DotNet distinto para cada usuario FTP. La raíz
/// se toma de las claims que añade <see cref="MultiUserMembershipProvider"/>,
/// de modo que dos usuarios nunca comparten la misma carpeta por accidente.
/// </summary>
public sealed class MultiUserFileSystemFactory : IFileSystemClassFactory
{
    private readonly ILoggerFactory _loggerFactory;

    public MultiUserFileSystemFactory(ILoggerFactory loggerFactory)
    {
        _loggerFactory = loggerFactory;
    }

    public Task<IUnixFileSystem> Create(IAccountInformation accountInformation)
    {
        var principal = accountInformation.FtpUser;
        var root = principal?.FindFirst(YFTPdClaimTypes.RootFolder)?.Value;
        if (string.IsNullOrWhiteSpace(root))
        {
            throw new InvalidOperationException("La cuenta FTP no tiene una carpeta raíz asignada.");
        }

        var readOnly = string.Equals(
            principal?.FindFirst(YFTPdClaimTypes.ReadOnly)?.Value,
            "1",
            StringComparison.Ordinal);

        var options = Options.Create(new DotNetFileSystemOptions
        {
            RootPath = root,
            AllowNonEmptyDirectoryDelete = false,
        });

        var provider = new DotNetFileSystemProvider(
            options,
            new FixedAccountDirectoryQuery(root),
            _loggerFactory.CreateLogger<DotNetFileSystemProvider>());

        var fileSystem = ((IFileSystemClassFactory)provider).Create(accountInformation);
        if (!readOnly)
        {
            return fileSystem;
        }

        return WrapReadOnlyAsync(fileSystem);
    }

    private static async Task<IUnixFileSystem> WrapReadOnlyAsync(Task<IUnixFileSystem> fileSystem)
    {
        var inner = await fileSystem.ConfigureAwait(false);
        return new ReadOnlyFileSystem(inner);
    }

    private sealed record FixedAccountDirectoryQuery(string Root) : IAccountDirectoryQuery
    {
        public IAccountDirectories GetDirectories(IAccountInformation accountInformation)
            => new FixedAccountDirectories(Root);
    }

    private sealed record FixedAccountDirectories(string Root) : IAccountDirectories
    {
        public string RootPath => Root;

        public string HomePath => Root;
    }
}
