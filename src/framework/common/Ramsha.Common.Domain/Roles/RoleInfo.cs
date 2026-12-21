namespace Ramsha.Common.Domain;

/// <summary>
/// Minimal role metadata read model shared across modules.
/// </summary>
public sealed record RoleInfo<TId>(TId Id, string? Name, bool IsDefault = false, bool IsSystem = false);
