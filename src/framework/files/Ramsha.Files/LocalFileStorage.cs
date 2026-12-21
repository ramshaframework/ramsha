using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Ramsha.Files;

/// <summary>
/// <see cref="IFileStorage"/> implementation that persists files on the local filesystem
/// with path-traversal and reparse-point checks and atomic same-directory staging.
/// </summary>
/// <param name="options">Configured file storage options.</param>
/// <param name="logger">Optional logger for upload cleanup and deletion errors.</param>
public class LocalFileStorage(
    IOptions<RamshaFilesOptions> options,
    ILogger<LocalFileStorage>? logger = null) : IFileStorage
{
    private readonly ILogger<LocalFileStorage> _logger = logger ?? NullLogger<LocalFileStorage>.Instance;
    private readonly RamshaFilesOptions _options = options.Value;

    /// <summary>
    /// Initializes a new instance of <see cref="LocalFileStorage"/> without a logger.
    /// </summary>
    /// <param name="options">Configured file storage options.</param>
    public LocalFileStorage(IOptions<RamshaFilesOptions> options)
        : this(options, null)
    {
    }

    /// <inheritdoc />
    public async Task<RamshaResult<FileStoreResponse>> SaveAsync(
        Stream stream,
        FileStoreInfo storeInfo,
        CancellationToken cancellationToken = default)
    {
        var relativePath = string.IsNullOrWhiteSpace(storeInfo.Directory)
            ? Path.GetFileName(storeInfo.FileName)
            : Path.Combine(storeInfo.Directory, Path.GetFileName(storeInfo.FileName));

        var fullPath = BuildFullPath(relativePath, storeInfo.IsPublic);

        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

        if (!storeInfo.Overwrite && File.Exists(fullPath))
        {
            return RamshaResults.Invalid("File already exists");
        }

        // Stage next to the destination so publication uses a same-filesystem
        // rename. Never truncate the old file until the new content is complete.
        var temporary = Path.Combine(
            Path.GetDirectoryName(fullPath)!,
            $".ramsha-upload-{Guid.NewGuid():N}.tmp");

        try
        {
            await using (var fileStream = new FileStream(
                temporary,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                _options.BufferSize,
                FileOptions.Asynchronous))
            {
                await stream.CopyToAsync(fileStream, cancellationToken);
                await fileStream.FlushAsync(cancellationToken);
            }

            cancellationToken.ThrowIfCancellationRequested();

            // Revalidate the target tree after a potentially long upload. The root
            // still must not be writable by untrusted local processes (TOCTOU).
            BuildFullPath(relativePath, storeInfo.IsPublic);

            try
            {
                File.Move(temporary, fullPath, storeInfo.Overwrite);
            }
            catch (IOException) when (!storeInfo.Overwrite && File.Exists(fullPath))
            {
                return RamshaResults.Invalid("File already exists");
            }

            return new FileStoreResponse(new RamshaFileInfo(relativePath, storeInfo.IsPublic), null);
        }
        finally
        {
            try
            {
                File.Delete(temporary);
            }
            catch (Exception cleanupError)
            {
                _logger.LogWarning(cleanupError, "Failed to clean up a staged file upload");
            }
        }
    }

    /// <inheritdoc />
    public Task<IRamshaResult> DeleteAsync(
        RamshaFileInfo fileInfo,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var fullPath = BuildFullPath(fileInfo.RelativePath, fileInfo.IsPublic);

            if (!File.Exists(fullPath))
            {
                return Task.FromResult<IRamshaResult>(RamshaResults.NotFound());
            }

            File.Delete(fullPath);

            return Task.FromResult<IRamshaResult>(RamshaResults.Success());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to delete a stored file");
            return Task.FromResult<IRamshaResult>(RamshaResults.InternalError());
        }
    }

    /// <inheritdoc />
    public Task<bool> ExistsAsync(
        RamshaFileInfo fileInfo,
        CancellationToken cancellationToken = default)
    {
        var fullPath = BuildFullPath(fileInfo.RelativePath, fileInfo.IsPublic);
        return Task.FromResult(File.Exists(fullPath));
    }

    /// <inheritdoc />
    public Task<Stream?> ReadAsync(
        RamshaFileInfo fileInfo,
        CancellationToken cancellationToken = default)
    {
        var fullPath = BuildFullPath(fileInfo.RelativePath, fileInfo.IsPublic);

        if (!File.Exists(fullPath))
        {
            return Task.FromResult<Stream?>(null);
        }

        Stream stream = new FileStream(
            fullPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            _options.BufferSize,
            true);

        return Task.FromResult<Stream?>(stream);
    }

    private string BuildFullPath(string relativePath, bool isPublic)
    {
        var root = Path.GetFullPath(isPublic
            ? _options.PublicRootFilesPath
            : _options.RootFilesPath);

        if (Path.IsPathRooted(relativePath))
        {
            throw new InvalidOperationException("Invalid file path");
        }

        var full = Path.GetFullPath(Path.Combine(root, relativePath));
        var comparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;
        var rootPrefix = Path.EndsInDirectorySeparator(root)
            ? root
            : root + Path.DirectorySeparatorChar;

        // A shared string prefix is not a directory boundary (Files vs FilesBackup).
        if (!full.StartsWith(rootPrefix, comparison))
        {
            throw new InvalidOperationException("Invalid file path");
        }

        // Do not follow existing symlinks/junctions inside the storage tree.
        // The tree must still be writable only by trusted processes to avoid
        // filesystem races between this check and opening the file.
        RejectLink(root);
        var current = root;
        foreach (var part in Path.GetRelativePath(root, full).Split(Path.DirectorySeparatorChar))
        {
            current = Path.Combine(current, part);
            RejectLink(current);
        }

        return full;
    }

    private static void RejectLink(string path)
    {
        try
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            {
                throw new InvalidOperationException("Symbolic links are not allowed in file storage");
            }
        }
        catch (FileNotFoundException)
        {
        }
        catch (DirectoryNotFoundException)
        {
        }
    }
}
