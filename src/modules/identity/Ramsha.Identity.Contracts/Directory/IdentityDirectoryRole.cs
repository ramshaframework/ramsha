namespace Ramsha.Identity.Contracts;

public sealed record IdentityDirectoryRole<TId>(TId Id, string? Name, bool IsBase);
