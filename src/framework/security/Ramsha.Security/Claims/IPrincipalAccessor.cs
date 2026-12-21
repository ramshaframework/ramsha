using System.Security.Claims;

namespace Ramsha.Security.Claims;

/// <summary>
/// Provides access to the ambient <see cref="ClaimsPrincipal"/> and supports scoped overrides.
/// </summary>
public interface IPrincipalAccessor
{
    /// <summary>
    /// Gets the current ambient <see cref="ClaimsPrincipal"/>, or <see langword="null"/> if unavailable.
    /// </summary>
    ClaimsPrincipal? Principal { get; }

    /// <summary>
    /// Temporarily replaces the ambient principal until the returned scope is disposed.
    /// </summary>
    /// <param name="principal">The temporary principal to activate.</param>
    IDisposable Change(ClaimsPrincipal? principal);
}

/// <summary>
/// Base class implementing <see cref="AsyncLocal{T}"/> principal overrides over a fallback source.
/// </summary>
public abstract class PrincipalAccessorBase : IPrincipalAccessor
{
    private readonly AsyncLocal<ClaimsPrincipal?> _currentPrincipal = new();

    /// <inheritdoc />
    public ClaimsPrincipal? Principal => _currentPrincipal.Value ?? GetClaimsPrincipal();

    /// <summary>
    /// Retrieves the default principal when no <see cref="Change"/> override is active.
    /// </summary>
    protected abstract ClaimsPrincipal? GetClaimsPrincipal();

    /// <inheritdoc />
    public virtual IDisposable Change(ClaimsPrincipal? principal)
    {
        return SetCurrent(principal);
    }

    private IDisposable SetCurrent(ClaimsPrincipal? principal)
    {
        var parent = Principal;
        _currentPrincipal.Value = principal;

        return new OnDispose<(AsyncLocal<ClaimsPrincipal?>, ClaimsPrincipal?)>(static state =>
        {
            var (currentPrincipal, parent) = state;
            currentPrincipal.Value = parent;
        }, (_currentPrincipal, parent));
    }
}
