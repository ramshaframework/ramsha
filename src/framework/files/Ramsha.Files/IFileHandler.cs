namespace Ramsha.Files;

/// <summary>
/// Low-level abstraction for persisting, reading, checking, and deleting files in a storage backend.
/// </summary>
public interface IFileStorage
{
    /// <summary>
    /// Saves the contents of <paramref name="stream"/> according to <paramref name="storeInfo"/>.
    /// </summary>
    /// <param name="stream">The readable stream containing the file contents.</param>
    /// <param name="storeInfo">Destination and write options for the file.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>A result containing metadata about the saved file, or an error result.</returns>
    Task<RamshaResult<FileStoreResponse>> SaveAsync(
        Stream stream,
        FileStoreInfo storeInfo,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Opens a readable stream for the specified file, or returns <see langword="null"/> if it does not exist.
    /// </summary>
    /// <param name="fileInfo">The descriptor identifying the stored file.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>A readable stream, or <see langword="null"/> when the file is missing.</returns>
    Task<Stream?> ReadAsync(
        RamshaFileInfo fileInfo,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes the specified file from storage.
    /// </summary>
    /// <param name="fileInfo">The descriptor identifying the stored file.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>A result indicating success, not found, or failure.</returns>
    Task<IRamshaResult> DeleteAsync(
        RamshaFileInfo fileInfo,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Checks whether the specified file exists in storage.
    /// </summary>
    /// <param name="fileInfo">The descriptor identifying the stored file.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns><see langword="true"/> if the file exists; otherwise, <see langword="false"/>.</returns>
    Task<bool> ExistsAsync(
        RamshaFileInfo fileInfo,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// High-level abstraction for application file operations.
/// </summary>
public interface IFileHandler
{
    /// <summary>
    /// Saves the contents of <paramref name="stream"/> according to <paramref name="storeInfo"/>.
    /// </summary>
    /// <param name="stream">The readable stream containing the file contents.</param>
    /// <param name="storeInfo">Destination and write options for the file.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>A result containing metadata about the saved file, or an error result.</returns>
    Task<RamshaResult<FileStoreResponse>> SaveAsync(
        Stream stream,
        FileStoreInfo storeInfo,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Retrieves a readable stream for the specified file, or returns <see langword="null"/> if it does not exist.
    /// </summary>
    /// <param name="fileInfo">The descriptor identifying the stored file.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>A readable stream, or <see langword="null"/> when the file is missing.</returns>
    Task<Stream?> GetAsync(
        RamshaFileInfo fileInfo,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes the specified file.
    /// </summary>
    /// <param name="fileInfo">The descriptor identifying the stored file.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>A result indicating success, not found, or failure.</returns>
    Task<IRamshaResult> DeleteAsync(
        RamshaFileInfo fileInfo,
        CancellationToken cancellationToken = default);
}
