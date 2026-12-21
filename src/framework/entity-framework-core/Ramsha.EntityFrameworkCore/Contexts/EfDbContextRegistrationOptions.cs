using Microsoft.Extensions.DependencyInjection;
using Ramsha.Common.Domain;

namespace Ramsha.EntityFrameworkCore;

/// <summary>
/// Builder interface for configuring EF Core DbContext registration options.
/// </summary>
public interface IEfDbContextRegistrationOptionsBuilder : IDbContextRegistrationOptionsBaseBuilder
{
}

/// <summary>
/// Registration options for an EF Core DbContext, including default repositories and query filters.
/// </summary>
public class EfDbContextRegistrationOptions : DbContextRegistrationOptionsBase, IEfDbContextRegistrationOptionsBuilder
{
    /// <summary>
    /// Initializes a new instance of <see cref="EfDbContextRegistrationOptions"/>.
    /// </summary>
    /// <param name="originalDbContextType">The concrete DbContext type being registered.</param>
    /// <param name="services">The DI service collection.</param>
    public EfDbContextRegistrationOptions(Type originalDbContextType, IServiceCollection services)
        : base(originalDbContextType, services)
    {
    }
}
