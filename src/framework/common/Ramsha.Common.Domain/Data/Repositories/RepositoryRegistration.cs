namespace Ramsha.Common.Domain;

/// <summary>
/// Metadata describing a custom repository registration and its exposed interfaces.
/// </summary>
public class CustomRepositoryRegistration
{
    /// <summary>
    /// Initializes a new instance of <see cref="CustomRepositoryRegistration"/>.
    /// </summary>
    public CustomRepositoryRegistration(Type repositoryType, bool selfRegister)
    {
        SelfRegister = selfRegister;
        RepositoryType = repositoryType;
    }

    /// <summary>Registers an additional interface contract exposed by this repository.</summary>
    public CustomRepositoryRegistration AddInterface(Type interfaceType)
    {
        if (!RepositoryInterfacesTypes.Any(x => x == interfaceType))
        {
            RepositoryInterfacesTypes.Add(interfaceType);
        }

        return this;
    }

    /// <summary>Gets or sets whether the concrete repository type itself is registered in DI.</summary>
    public bool SelfRegister { get; set; }

    /// <summary>Gets or sets the concrete repository implementation type.</summary>
    public Type RepositoryType { get; set; }

    /// <summary>Gets or sets the custom interface contracts exposed by the repository.</summary>
    public List<Type> RepositoryInterfacesTypes { get; set; } = [];
}
