using Microsoft.Extensions.DependencyInjection;
using Ramsha.Identity.Domain;

namespace Ramsha.Identity.Persistence.Extensions;

/// <summary>
/// <see cref="RamshaIdentityOptions"/> extensions for enabling EF Core identity persistence.
/// </summary>
public static class RamshaIdentityOptionsExtensions
{
    /// <summary>Configures EF Core DbContext, repositories, and stores for identity.</summary>
    public static RamshaIdentityOptions AddEntityFrameworkCore(this RamshaIdentityOptions options)
    {
        options.ConfigureIdentity(builder =>
        {
            builder
                .AddRamshaIdentityEntityFrameworkCore();
        });
        return options;
    }
}
