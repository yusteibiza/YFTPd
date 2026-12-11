using FubarDev.FtpServer;
using FubarDev.FtpServer.BackgroundTransfer;
using FubarDev.FtpServer.FileSystem;

namespace YFTPd.Core.Servers;

/// <summary>
/// Envuelve el sistema de archivos de FubarDev para denegar cualquier operación de escritura.
/// </summary>
public sealed class ReadOnlyFileSystem : IUnixFileSystem
{
    private readonly IUnixFileSystem _inner;

    public ReadOnlyFileSystem(IUnixFileSystem inner)
    {
        _inner = inner;
    }

    public bool SupportsAppend => false;

    public bool SupportsNonEmptyDirectoryDelete => false;

    public StringComparer FileSystemEntryComparer => _inner.FileSystemEntryComparer;

    public IUnixDirectoryEntry Root => _inner.Root;

    public Task<IReadOnlyList<IUnixFileSystemEntry>> GetEntriesAsync(IUnixDirectoryEntry directoryEntry, CancellationToken cancellationToken)
        => _inner.GetEntriesAsync(directoryEntry, cancellationToken);

    public Task<IUnixFileSystemEntry?> GetEntryByNameAsync(IUnixDirectoryEntry directoryEntry, string name, CancellationToken cancellationToken)
        => _inner.GetEntryByNameAsync(directoryEntry, name, cancellationToken);

    public Task<Stream> OpenReadAsync(IUnixFileEntry fileEntry, long startPosition, CancellationToken cancellationToken)
        => _inner.OpenReadAsync(fileEntry, startPosition, cancellationToken);

    public Task<IUnixFileSystemEntry> MoveAsync(IUnixDirectoryEntry parent, IUnixFileSystemEntry source, IUnixDirectoryEntry target, string fileName, CancellationToken cancellationToken)
        => Task.FromException<IUnixFileSystemEntry>(ReadOnly());

    public Task UnlinkAsync(IUnixFileSystemEntry entry, CancellationToken cancellationToken)
        => Task.FromException(ReadOnly());

    public Task<IUnixDirectoryEntry> CreateDirectoryAsync(IUnixDirectoryEntry targetDirectory, string directoryName, CancellationToken cancellationToken)
        => Task.FromException<IUnixDirectoryEntry>(ReadOnly());

    public Task<IBackgroundTransfer?> AppendAsync(IUnixFileEntry fileEntry, long? startPosition, Stream data, CancellationToken cancellationToken)
        => Task.FromException<IBackgroundTransfer?>(ReadOnly());

    public Task<IBackgroundTransfer?> CreateAsync(IUnixDirectoryEntry targetDirectory, string fileName, Stream data, CancellationToken cancellationToken)
        => Task.FromException<IBackgroundTransfer?>(ReadOnly());

    public Task<IBackgroundTransfer?> ReplaceAsync(IUnixFileEntry fileEntry, Stream data, CancellationToken cancellationToken)
        => Task.FromException<IBackgroundTransfer?>(ReadOnly());

    public Task<IUnixFileSystemEntry> SetMacTimeAsync(IUnixFileSystemEntry entry, DateTimeOffset? modify, DateTimeOffset? access, DateTimeOffset? create, CancellationToken cancellationToken)
        => Task.FromException<IUnixFileSystemEntry>(ReadOnly());

    private static NotSupportedException ReadOnly() => new("El servidor está configurado en modo de solo lectura.");
}

public sealed class ReadOnlyFileSystemFactory : IFileSystemClassFactory
{
    private readonly IFileSystemClassFactory _inner;

    public ReadOnlyFileSystemFactory(IFileSystemClassFactory inner)
    {
        _inner = inner;
    }

    public async Task<IUnixFileSystem> Create(IAccountInformation accountInformation)
    {
        var fileSystem = await _inner.Create(accountInformation).ConfigureAwait(false);
        return new ReadOnlyFileSystem(fileSystem);
    }
}
