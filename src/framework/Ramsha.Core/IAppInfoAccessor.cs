namespace Ramsha;

/// <summary>
/// Exposes identifying metadata for the running Ramsha application instance.
/// </summary>
public interface IAppInfoAccessor
{
    /// <summary>Gets the configured application name, if available.</summary>
    string? ApplicationName { get; }

    /// <summary>Gets the unique identifier generated for this application instance.</summary>
    string InstanceId { get; }
}
