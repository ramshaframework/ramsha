namespace Ramsha.Authorization;

/// <summary>
/// Configuration options registering permission value resolvers and definition providers.
/// </summary>
public class RamshaPermissionOptions
{
    /// <summary>
    /// Gets the ordered list of <see cref="IPermissionValueResolver"/> types queried during authorization checks.
    /// </summary>
    public ITypeList<IPermissionValueResolver> ValueResolvers { get; }

    /// <summary>
    /// Gets the list of <see cref="IPermissionDefinitionProvider"/> types contributing permission definitions.
    /// </summary>
    public ITypeList<IPermissionDefinitionProvider> DefinitionProviders { get; }

    /// <summary>
    /// Initializes a new instance of <see cref="RamshaPermissionOptions"/>.
    /// </summary>
    public RamshaPermissionOptions()
    {
        ValueResolvers = new TypeList<IPermissionValueResolver>();
        DefinitionProviders = new TypeList<IPermissionDefinitionProvider>();
    }
}
