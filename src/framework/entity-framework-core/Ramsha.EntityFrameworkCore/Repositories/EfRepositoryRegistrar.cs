using Ramsha.Common.Domain;

namespace Ramsha.EntityFrameworkCore;

/// <summary>
/// Registers default <see cref="EFCoreRepository{TDbContext, TEntity}"/> and
/// <see cref="EFCoreRepository{TDbContext, TEntity, TId}"/> implementations for every entity set on a DbContext.
/// </summary>
public class EfRepositoryRegistrar : RepositoryRegistrar<EfDbContextRegistrationOptions>
{
    /// <summary>
    /// Initializes a new instance of <see cref="EfRepositoryRegistrar"/>.
    /// </summary>
    /// <param name="options">The DbContext registration options.</param>
    public EfRepositoryRegistrar(EfDbContextRegistrationOptions options)
        : base(options)
    {
    }

    /// <inheritdoc />
    protected override IEnumerable<Type> GetEntityTypes(Type dbContextType)
    {
        return DbContextHelper.GetEntityTypes(dbContextType);
    }

    /// <inheritdoc />
    protected override Type GetRepositoryType(Type dbContextType, Type entityType)
    {
        return typeof(EFCoreRepository<,>).MakeGenericType(dbContextType, entityType);
    }

    /// <inheritdoc />
    protected override Type GetRepositoryType(Type dbContextType, Type entityType, Type primaryKeyType)
    {
        return typeof(EFCoreRepository<,,>).MakeGenericType(dbContextType, entityType, primaryKeyType);
    }
}
