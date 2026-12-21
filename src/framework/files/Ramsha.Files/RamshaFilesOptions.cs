namespace Ramsha.Files;

/// <summary>
/// Configuration options for <see cref="LocalFileStorage"/>.
/// </summary>
public class RamshaFilesOptions
{
    /// <summary>
    /// Gets or sets the root directory path for private files.
    /// </summary>
    public string RootFilesPath { get; set; } = "Files";

    /// <summary>
    /// Gets or sets the root directory path for publicly accessible files.
    /// </summary>
    public string PublicRootFilesPath { get; set; }

    /// <summary>
    /// Gets or sets the buffer size, in bytes, used for file stream operations.
    /// </summary>
    public int BufferSize { get; set; } = 81920;
}
