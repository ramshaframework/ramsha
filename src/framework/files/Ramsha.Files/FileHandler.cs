namespace Ramsha.Files;

/// <summary>
/// Default <see cref="IFileHandler"/> implementation that delegates operations to <see cref="IFileStorage"/>.
/// </summary>
/// <param name="storage">The underlying file storage provider.</param>
public class FileHandler(IFileStorage storage) : IFileHandler
{
    /// <inheritdoc />
    public async Task<IRamshaResult> DeleteAsync(
        RamshaFileInfo fileInfo,
        CancellationToken cancellationToken = default)
    {
        return await storage.DeleteAsync(fileInfo, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<Stream?> GetAsync(
        RamshaFileInfo fileInfo,
        CancellationToken cancellationToken = default)
    {
        return await storage.ReadAsync(fileInfo, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<RamshaResult<FileStoreResponse>> SaveAsync(
        Stream stream,
        FileStoreInfo storeInfo,
        CancellationToken cancellationToken = default)
    {
        return await storage.SaveAsync(stream, storeInfo, cancellationToken);
    }
}
