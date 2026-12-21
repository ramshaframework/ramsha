namespace Ramsha;

/// <summary>
/// Configures ordered initialization and shutdown hook contributor types.
/// </summary>
public class RamshaHooksOptions
{
    /// <summary>Gets the ordered list of initialization hook contributor types.</summary>
    public ITypeList<IInitHookContributor> InitHookContributors { get; }

    /// <summary>Gets the ordered list of shutdown hook contributor types.</summary>
    public ITypeList<IShutdownHookContributor> ShutdownHookContributors { get; }

    /// <summary>Initializes a new instance of <see cref="RamshaHooksOptions"/>.</summary>
    public RamshaHooksOptions()
    {
        InitHookContributors = new TypeList<IInitHookContributor>();
        ShutdownHookContributors = new TypeList<IShutdownHookContributor>();
    }
}
