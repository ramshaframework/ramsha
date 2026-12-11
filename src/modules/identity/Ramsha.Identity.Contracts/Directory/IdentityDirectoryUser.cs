namespace Ramsha.Identity.Contracts;

/// <summary>Minimal read projection. Never contains password hashes, tokens, claims or security stamps.</summary>
public sealed record IdentityDirectoryUser<TId>(TId Id, string? UserName, string? Email, bool IsLockedOut);
