namespace Ramsha;

/// <summary>
/// Engine contract for hosts that build their own <see cref="IServiceProvider"/> externally.
/// </summary>
public interface IExternalRamshaEngine : IRamshaEngine
{
    /// <summary>Assigns the externally built service provider to this engine.</summary>
    void SetServiceProvider(IServiceProvider serviceProvider);

    /// <summary>Assigns the service provider and runs initialization hooks.</summary>
    Task Initialize(IServiceProvider serviceProvider);
}
