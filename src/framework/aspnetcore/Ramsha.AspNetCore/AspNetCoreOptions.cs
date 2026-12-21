namespace Ramsha.AspNetCore;

/// <summary>
/// Options controlling default middleware added by <see cref="AspNetCorePipelineContributor"/>.
/// </summary>
public class AspNetCoreOptions
{
    /// <summary>Gets or sets whether HTTPS redirection middleware is enabled.</summary>
    public bool HttpsRedirection { get; set; } = true;

    /// <summary>Gets or sets whether the global exception handler middleware is enabled.</summary>
    public bool ExceptionHandler { get; set; } = true;
}
