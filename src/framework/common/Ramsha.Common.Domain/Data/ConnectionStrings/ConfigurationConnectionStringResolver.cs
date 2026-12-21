using Microsoft.Extensions.Options;

namespace Ramsha.Common.Domain;

/// <summary>
/// Default <see cref="IConnectionStringResolver"/> reading entries from <see cref="ConnectionStringsOptions"/>.
/// </summary>
public class DefaultConnectionStringResolver(IOptions<ConnectionStringsOptions> options) : IConnectionStringResolver
{
    /// <inheritdoc />
    public string? Resolve(string? connectionStringName = null)
    {
        return options.Value.Get(connectionStringName ?? "Default");
    }

    /// <inheritdoc />
    public Task<string?> ResolveAsync(string? connectionStringName = null)
    {
        return Task.FromResult(Resolve(connectionStringName));
    }
}
