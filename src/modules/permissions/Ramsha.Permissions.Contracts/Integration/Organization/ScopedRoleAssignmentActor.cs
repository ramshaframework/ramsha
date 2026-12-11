namespace Ramsha.Permissions.Contracts;

/// <summary>Authenticated caller identity for scoped role-assignment operations.</summary>
public sealed record ScopedRoleAssignmentActor(Guid UserId, string? UserName);
