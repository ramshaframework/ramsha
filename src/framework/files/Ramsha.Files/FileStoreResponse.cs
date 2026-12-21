namespace Ramsha.Files;

/// <summary>
/// Represents the result of successfully saving a file to storage.
/// </summary>
/// <param name="FileInfo">The descriptor identifying the stored file.</param>
/// <param name="Url">An optional public URL for accessing the stored file.</param>
public record FileStoreResponse(RamshaFileInfo FileInfo, string? Url);
