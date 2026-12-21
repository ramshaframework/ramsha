using Microsoft.Extensions.DependencyInjection;

namespace Ramsha.Common.Domain;

/// <summary>
/// Base builder capturing DbContext replacement, default/custom repository registrations,
/// and global query filter providers for persistence integrations.
/// </summary>
public abstract class DbContextRegistrationOptionsBase : IDbContextRegistrationOptionsBaseBuilder
{
    /// <summary>Gets the concrete DbContext type being registered.</summary>
    public Type OriginalDbContextType { get; }

    /// <summary>Gets the DI service collection.</summary>
    public IServiceCollection Services { get; }

    /// <summary>Gets DbContext interface/base types mapped to replacement implementations.</summary>
    public Dictionary<Type, Type?> ReplacedDbContextTypes { get; }

    /// <summary>Gets the DbContext type used by default generic repositories.</summary>
    public Type DefaultRepositoryDbContextType { get; protected set; }

    /// <summary>Gets the custom generic repository implementation type with primary key, if set.</summary>
    public Type? DefaultRepositoryImplementationType { get; private set; }

    /// <summary>Gets the custom generic repository implementation type without primary key, if set.</summary>
    public Type? DefaultRepositoryImplementationTypeWithoutKey { get; private set; }

    /// <summary>Gets whether default repositories should be registered automatically.</summary>
    public bool RegisterDefaultRepositories { get; private set; }

    /// <summary>Gets whether default repositories should include non-aggregate entities.</summary>
    public bool IncludeAllEntitiesForDefaultRepositories { get; private set; }

    /// <summary>Gets custom repository registrations keyed by entity type.</summary>
    public Dictionary<Type, CustomRepositoryRegistration> CustomRepositories { get; }

    /// <summary>Gets explicitly requested default repository entity types.</summary>
    public List<Type> SpecifiedDefaultRepositories { get; }

    /// <summary>Gets registered global query filter provider types.</summary>
    public List<Type> GlobalQueryFilterProviders { get; }

    /// <summary>Gets whether explicit default repository implementation types were configured.</summary>
    public bool SpecifiedDefaultRepositoryTypes => DefaultRepositoryImplementationType != null && DefaultRepositoryImplementationTypeWithoutKey != null;

    /// <summary>
    /// Initializes a new instance of <see cref="DbContextRegistrationOptionsBase"/>.
    /// </summary>
    protected DbContextRegistrationOptionsBase(Type originalDbContextType, IServiceCollection services)
    {
        OriginalDbContextType = originalDbContextType;
        Services = services;
        DefaultRepositoryDbContextType = originalDbContextType;
        CustomRepositories = [];
        ReplacedDbContextTypes = [];
        SpecifiedDefaultRepositories = [];
        GlobalQueryFilterProviders = [];
    }

    /// <inheritdoc />
    public IDbContextRegistrationOptionsBaseBuilder ReplaceDbContext<TOtherDbContext>()
    {
        return ReplaceDbContext(typeof(TOtherDbContext));
    }

    /// <inheritdoc />
    public IDbContextRegistrationOptionsBaseBuilder ReplaceDbContext<TOtherDbContext, TTargetDbContext>()
    {
        return ReplaceDbContext(typeof(TOtherDbContext), typeof(TTargetDbContext));
    }

    /// <inheritdoc />
    public IDbContextRegistrationOptionsBaseBuilder ReplaceDbContext(Type otherDbContextType, Type? targetDbContextType = null)
    {
        if (!otherDbContextType.IsAssignableFrom(OriginalDbContextType))
        {
            throw new Exception($"{OriginalDbContextType.AssemblyQualifiedName} should inherit/implement {otherDbContextType.AssemblyQualifiedName}!");
        }

        ReplacedDbContextTypes[otherDbContextType] = targetDbContextType;

        return this;
    }

    /// <inheritdoc />
    public IDbContextRegistrationOptionsBaseBuilder AddDefaultRepositories(bool includeAllEntities = false)
    {
        RegisterDefaultRepositories = true;
        IncludeAllEntitiesForDefaultRepositories = includeAllEntities;

        return this;
    }

    /// <summary>Enables default repositories bound to <paramref name="defaultRepositoryDbContextType"/>.</summary>
    public IDbContextRegistrationOptionsBaseBuilder AddDefaultRepositories(Type defaultRepositoryDbContextType, bool includeAllEntities = false)
    {
        if (!defaultRepositoryDbContextType.IsAssignableFrom(OriginalDbContextType))
        {
            throw new Exception($"{OriginalDbContextType.AssemblyQualifiedName} should inherit/implement {defaultRepositoryDbContextType.AssemblyQualifiedName}!");
        }

        DefaultRepositoryDbContextType = defaultRepositoryDbContextType;

        return AddDefaultRepositories(includeAllEntities);
    }

    /// <inheritdoc />
    public IDbContextRegistrationOptionsBaseBuilder AddDefaultRepositories<TDefaultRepositoryDbContext>(bool includeAllEntities = false)
    {
        return AddDefaultRepositories(typeof(TDefaultRepositoryDbContext), includeAllEntities);
    }

    /// <inheritdoc />
    public IDbContextRegistrationOptionsBaseBuilder AddDefaultRepository<TEntity>()
    {
        return AddDefaultRepository(typeof(TEntity));
    }

    /// <inheritdoc />
    public IDbContextRegistrationOptionsBaseBuilder AddDefaultRepository(Type entityType)
    {
        if (SpecifiedDefaultRepositories.Any())
        {
            SpecifiedDefaultRepositories.Add(entityType);
        }

        return this;
    }

    /// <summary>Registers a global query filter provider type.</summary>
    public IDbContextRegistrationOptionsBaseBuilder AddGlobalQueryFilterProvider(Type filterProviderType)
    {
        if (!GlobalQueryFilterProviders.Any(x => x == filterProviderType))
        {
            GlobalQueryFilterProviders.Add(filterProviderType);
        }

        return this;
    }

    /// <inheritdoc />
    public IDbContextRegistrationOptionsBaseBuilder AddGlobalQueryFilterProvider<TProvider>()
        where TProvider : IGlobalQueryFilterProvider
    {
        AddGlobalQueryFilterProvider(typeof(TProvider));
        return this;
    }

    /// <inheritdoc />
    public IDbContextRegistrationOptionsBaseBuilder AddRepository<TEntity, TRepository>()
    {
        var repositoryType = typeof(TRepository);
        if (!CustomRepositories.ContainsKey(typeof(TEntity)))
        {
            CustomRepositories[typeof(TEntity)] = new CustomRepositoryRegistration(repositoryType, true);
        }
        else
        {
            CustomRepositories[typeof(TEntity)].SelfRegister = true;
        }

        return this;
    }

    /// <inheritdoc />
    public IDbContextRegistrationOptionsBaseBuilder AddRepository<TEntity, TRepositoryInterface, TRepositoryImplementation>()
        where TRepositoryImplementation : TRepositoryInterface
    {
        var repositoryType = typeof(TRepositoryImplementation);
        var repositoryInterface = typeof(TRepositoryInterface);
        var entityType = typeof(TEntity);

        if (!CustomRepositories.ContainsKey(entityType))
        {
            CustomRepositories[entityType] = new CustomRepositoryRegistration(repositoryType, false)
                .AddInterface(repositoryInterface);
        }
        else
        {
            CustomRepositories[typeof(TEntity)].AddInterface(repositoryInterface);
        }

        return this;
    }

    /// <inheritdoc />
    public IDbContextRegistrationOptionsBaseBuilder SetDefaultRepositoryClasses(
        Type repositoryImplementationType,
        Type repositoryImplementationTypeWithoutKey)
    {
        DefaultRepositoryImplementationType = repositoryImplementationType;
        DefaultRepositoryImplementationTypeWithoutKey = repositoryImplementationTypeWithoutKey;

        return this;
    }
}
