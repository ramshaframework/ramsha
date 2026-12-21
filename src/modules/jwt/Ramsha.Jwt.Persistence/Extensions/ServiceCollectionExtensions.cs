using Ramsha.Jwt.Domain;
using Ramsha.Jwt.Persistence;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// DI registration helpers for JWT persistence services.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>Registers <see cref="JwtDbContext"/> and its refresh token repository.</summary>
    public static IServiceCollection AddJwtPersistenceServices(this IServiceCollection services)
    {
        services.AddRamshaDbContext<IJwtDbContext, JwtDbContext>(options =>
        {
            options.AddRepository<RamshaRefreshToken, IRefreshTokenRepository, EFCoreRefreshTokenRepository>();
        });

        return services;
    }
}
