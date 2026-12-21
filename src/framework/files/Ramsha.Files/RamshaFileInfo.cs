namespace Ramsha.Files;

/// <summary>
/// Identifies a stored file by its relative path and visibility scope.
/// </summary>
/// <param name="RelativePath">The file path relative to the configured storage root.</param>
/// <param name="IsPublic">Whether the file resides under the public storage root.</param>
public record RamshaFileInfo(string RelativePath, bool IsPublic);
