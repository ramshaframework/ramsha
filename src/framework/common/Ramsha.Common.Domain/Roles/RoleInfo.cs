namespace Ramsha.Common.Domain;

public sealed record RoleInfo<TId>(TId Id, string? Name, bool IsBase = false);
