namespace Ramsha.Files;

/// <summary>
/// Describes where and how a file should be saved in storage.
/// </summary>
/// <param name="FileName">The target file name.</param>
/// <param name="Directory">The relative target directory within the storage root.</param>
/// <param name="Overwrite">Whether an existing file at the destination may be overwritten.</param>
/// <param name="IsPublic">Whether the file should be stored under the public storage root.</param>
public record FileStoreInfo(
    string FileName,
    string Directory,
    bool Overwrite = false,
    bool IsPublic = false);
