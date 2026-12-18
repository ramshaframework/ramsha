using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Ramsha.Security.Claims;

namespace Ramsha.AspNetCore.Security.Claims;

/// <summary>Runs after authentication for cookies, JWT and other ASP.NET authentication handlers.
/// Earlier host transformations run first; Ramsha's authoritative refresh runs last.</summary>
public sealed class RamshaDynamicClaimsTransformation(IRamshaDynamicClaimsTransformer dynamicClaims,
    IClaimsTransformation? previous, IHttpContextAccessor http) : IClaimsTransformation
{
    private readonly object sync = new();
    private readonly Dictionary<ClaimsPrincipal, Lazy<Task<ClaimsPrincipal>>> transformed = new(ReferenceEqualityComparer.Instance);

    public Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        Lazy<Task<ClaimsPrincipal>> pending;
        lock (sync)
        {
            if (!transformed.TryGetValue(principal, out pending!))
            {
                pending = new(() => TransformCoreAsync(principal), LazyThreadSafetyMode.ExecutionAndPublication);
                transformed.Add(principal, pending);
            }
        }
        return pending.Value;
    }

    private async Task<ClaimsPrincipal> TransformCoreAsync(ClaimsPrincipal principal)
    {
        // Isolate the original authentication ticket from host transformations too.
        var clone = new ClaimsPrincipal(principal.Identities.Select(x => x.Clone()));
        var prepared = previous is null ? clone : await previous.TransformAsync(clone);
        var result = await dynamicClaims.TransformAsync(prepared, http.HttpContext?.RequestAborted ?? default);
        lock (sync) transformed.TryAdd(result, new(() => Task.FromResult(result)));
        return result;
    }
}
