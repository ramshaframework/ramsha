using Ramsha.Common.Domain;

namespace Ramsha.EntityFrameworkCore;

/// <summary>
/// Registers discovered <see cref="IEFGlobalQueryFilterProvider{TDbContext}"/> implementations
/// during EF Core DbContext registration.
/// </summary>
public class EFGlobalQueryFilterRegistrar : GlobalQueryFilterRegistrar<EfDbContextRegistrationOptions>
{
    /// <summary>
    /// Initializes a new instance of <see cref="EFGlobalQueryFilterRegistrar"/>.
    /// </summary>
    /// <param name="options">The DbContext registration options.</param>
    public EFGlobalQueryFilterRegistrar(EfDbContextRegistrationOptions options)
        : base(options)
    {
    }

    /// <inheritdoc />
    protected override Type GetGlobalQueryProviderInterface(Type dbContextType)
    {
        return typeof(IEFGlobalQueryFilterProvider<>).MakeGenericType(dbContextType);
    }
}
