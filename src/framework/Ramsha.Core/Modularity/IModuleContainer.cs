namespace Ramsha;

/// <summary>
/// Exposes the ordered list of modules loaded by a Ramsha engine.
/// </summary>
public interface IModuleContainer
{
    /// <summary>Gets the loaded module descriptors.</summary>
    IReadOnlyList<IModuleDescriptor> Modules { get; }
}
