using Microsoft.Extensions.DependencyInjection;

namespace Ramsha.Common.Domain;

/// <summary>
/// Builder contract for configuring DbContext repositories, replacements, and query filters.
/// </summary>
public interface IDbContextRegistrationOptionsBaseBuilder
{
    /// <summary>Gets the DI service collection.</summary>
    IServiceCollection Services { get; }

    /// <summary>Enables automatic registration of default generic repositories.</summary>
    IDbContextRegistrationOptionsBaseBuilder AddDefaultRepositories(bool includeAllEntities = false);

    /// <summary>Enables default generic repositories bound to <typeparamref name="TDefaultRepositoryDbContext"/>.</summary>
    IDbContextRegistrationOptionsBaseBuilder AddDefaultRepositories<TDefaultRepositoryDbContext>(bool includeAllEntities = false);

    /// <summary>Registers a default repository for <typeparamref name="TEntity"/>.</summary>
    IDbContextRegistrationOptionsBaseBuilder AddDefaultRepository<TEntity>();

    /// <summary>Registers a global query filter provider.</summary>
    IDbContextRegistrationOptionsBaseBuilder AddGlobalQueryFilterProvider<TProvider>()
        where TProvider : IGlobalQueryFilterProvider;

    /// <summary>Registers a default repository for <paramref name="entityType"/>.</summary>
    IDbContextRegistrationOptionsBaseBuilder AddDefaultRepository(Type entityType);

    /// <summary>Registers a custom repository class for <typeparamref name="TEntity"/>.</summary>
    IDbContextRegistrationOptionsBaseBuilder AddRepository<TEntity, TRepository>();

    /// <summary>Registers a custom repository implementation and interface for <typeparamref name="TEntity"/>.</summary>
    IDbContextRegistrationOptionsBaseBuilder AddRepository<TEntity, TRepositoryInterface, TRepositoryImplementation>()
        where TRepositoryImplementation : TRepositoryInterface;

    /// <summary>Overrides the default generic repository implementation classes.</summary>
    IDbContextRegistrationOptionsBaseBuilder SetDefaultRepositoryClasses(Type repositoryImplementationType, Type repositoryImplementationTypeWithoutKey);

    /// <summary>Replaces <typeparamref name="TOtherDbContext"/> with the DbContext being registered.</summary>
    IDbContextRegistrationOptionsBaseBuilder ReplaceDbContext<TOtherDbContext>();

    /// <summary>Replaces <typeparamref name="TOtherDbContext"/> with <typeparamref name="TTargetDbContext"/>.</summary>
    IDbContextRegistrationOptionsBaseBuilder ReplaceDbContext<TOtherDbContext, TTargetDbContext>();

    /// <summary>Replaces <paramref name="otherDbContextType"/> with <paramref name="targetDbContextType"/>.</summary>
    IDbContextRegistrationOptionsBaseBuilder ReplaceDbContext(Type otherDbContextType, Type? targetDbContextType = null);
}
