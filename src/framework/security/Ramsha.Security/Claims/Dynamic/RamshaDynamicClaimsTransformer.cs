using System.Security.Claims;

namespace Ramsha.Security.Claims;

/// <summary>Never mutates an authentication handler's cached ticket. Failures are not replaced
/// with the original principal, and no success marker is accepted from untrusted claims.</summary>
public sealed class RamshaDynamicClaimsTransformer(IEnumerable<IRamshaDynamicClaimsContributor> contributors)
    : IRamshaDynamicClaimsTransformer
{
    private readonly IRamshaDynamicClaimsContributor[] contributors = contributors.OrderBy(x => x.Order).ToArray();
    private readonly object sync = new();
    private readonly Dictionary<ClaimsPrincipal, Lazy<Task<ClaimsPrincipal>>> snapshots = new(ReferenceEqualityComparer.Instance);

    public Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(principal);
        cancellationToken.ThrowIfCancellationRequested();
        if (contributors.Length == 0 || !principal.Identities.Any(x => x.IsAuthenticated)) return Task.FromResult(principal);
        Lazy<Task<ClaimsPrincipal>> pending;
        lock (sync)
        {
            if (!snapshots.TryGetValue(principal, out pending!))
            {
                pending = new(() => RefreshAsync(principal, cancellationToken), LazyThreadSafetyMode.ExecutionAndPublication);
                snapshots.Add(principal, pending);
            }
        }
        return pending.Value;
    }

    private async Task<ClaimsPrincipal> RefreshAsync(ClaimsPrincipal original, CancellationToken ct)
    {
        var clone = new ClaimsPrincipal(original.Identities.Select(x => x.Clone()));
        var context = new RamshaDynamicClaimsContext(clone);
        foreach (var contributor in contributors)
        {
            ct.ThrowIfCancellationRequested();
            await contributor.ContributeAsync(context, ct);
        }
        lock (sync) snapshots.TryAdd(clone, new(() => Task.FromResult(clone)));
        return clone;
    }
}
