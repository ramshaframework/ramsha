using Microsoft.Extensions.DependencyInjection;

namespace Ramsha.Common.Domain;

/// <summary>
/// Base registrar adding custom and default repository registrations declared in <see cref="DbContextRegistrationOptionsBase"/>.
/// </summary>
/// <typeparam name="TOptions">The DbContext registration options type.</typeparam>
public abstract class RepositoryRegistrar<TOptions>
    where TOptions : DbContextRegistrationOptionsBase
{
    /// <summary>Gets the DbContext registration options.</summary>
    public TOptions Options { get; }

    /// <summary>
    /// Initializes a new instance of <see cref="RepositoryRegistrar{TOptions}"/>.
    /// </summary>
    protected RepositoryRegistrar(TOptions options)
    {
        Options = options;
    }

    /// <summary>Registers custom, default, and explicitly specified repositories.</summary>
    public virtual void AddRepositories()
    {
        RegisterCustomRepositories();
        RegisterDefaultRepositories();
        RegisterSpecifiedDefaultRepositories();
    }

    /// <summary>Registers custom repository types, interfaces, and generic replacements.</summary>
    protected virtual void RegisterCustomRepositories()
    {
        foreach (var customRepository in Options.CustomRepositories)
        {
            if (customRepository.Value.SelfRegister)
            {
                // Register the repository itself
                Options.Services.RegisterCustomRepository(customRepository.Value.RepositoryType);
            }

            // Register the repository interfaces
            foreach (var interfaceType in customRepository.Value.RepositoryInterfacesTypes)
            {
                Options.Services.RegisterCustomRepository(interfaceType, customRepository.Value.RepositoryType);
            }

            // Replace the generic repositories
            Options.Services.RegisterDefaultRepository(customRepository.Key, customRepository.Value.RepositoryType, replaceExisting: true);
        }
    }

    /// <summary>Registers default generic repositories for eligible entities discovered on the DbContext.</summary>
    protected virtual void RegisterDefaultRepositories()
    {
        if (!Options.RegisterDefaultRepositories)
        {
            return;
        }

        foreach (var entityType in GetEntityTypes(Options.OriginalDbContextType))
        {
            if (!ShouldRegisterDefaultRepositoryFor(entityType))
            {
                continue;
            }

            RegisterDefaultRepository(entityType);
        }
    }

    /// <summary>Registers default repositories for explicitly listed entity types.</summary>
    protected virtual void RegisterSpecifiedDefaultRepositories()
    {
        foreach (var entityType in Options.SpecifiedDefaultRepositories)
        {
            if (!Options.CustomRepositories.ContainsKey(entityType))
            {
                RegisterDefaultRepository(entityType);
            }
        }
    }

    /// <summary>Registers the default repository for a single entity type.</summary>
    protected virtual void RegisterDefaultRepository(Type entityType)
    {
        Options.Services.RegisterDefaultRepository(
            entityType,
            GetDefaultRepositoryImplementationType(entityType));
    }

    /// <summary>Resolves the closed generic repository implementation type for <paramref name="entityType"/>.</summary>
    protected virtual Type GetDefaultRepositoryImplementationType(Type entityType)
    {
        var primaryKeyType = EntityHelper.FindPrimaryKeyType(entityType);

        if (primaryKeyType == null)
        {
            return Options.SpecifiedDefaultRepositoryTypes
                ? Options.DefaultRepositoryImplementationTypeWithoutKey!.MakeGenericType(entityType)
                : GetRepositoryType(Options.DefaultRepositoryDbContextType, entityType);
        }

        return Options.SpecifiedDefaultRepositoryTypes
            ? Options.DefaultRepositoryImplementationType!.MakeGenericType(entityType, primaryKeyType)
            : GetRepositoryType(Options.DefaultRepositoryDbContextType, entityType, primaryKeyType);
    }

    /// <summary>Determines whether a default repository should be registered for <paramref name="entityType"/>.</summary>
    protected virtual bool ShouldRegisterDefaultRepositoryFor(Type entityType)
    {
        if (!Options.RegisterDefaultRepositories)
        {
            return false;
        }

        if (Options.CustomRepositories.ContainsKey(entityType))
        {
            return false;
        }

        if (!Options.IncludeAllEntitiesForDefaultRepositories && !typeof(IAggregateRoot<>).IsAssignableFrom(entityType))
        {
            return false;
        }

        return true;
    }

    /// <summary>Returns all entity types hosted by <paramref name="dbContextType"/>.</summary>
    protected abstract IEnumerable<Type> GetEntityTypes(Type dbContextType);

    /// <summary>Returns the closed repository type without primary key.</summary>
    protected abstract Type GetRepositoryType(Type dbContextType, Type entityType);

    /// <summary>Returns the closed repository type with primary key.</summary>
    protected abstract Type GetRepositoryType(Type dbContextType, Type entityType, Type primaryKeyType);
}
