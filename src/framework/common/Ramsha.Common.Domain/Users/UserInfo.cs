namespace Ramsha.Common.Domain;

/// <summary>
/// Minimal user read model; no credentials, tokens, claims or security stamps.
/// </summary>
public sealed record UserInfo<TId>(TId Id, string? UserName, string? Email = null, bool IsLockedOut = false);
