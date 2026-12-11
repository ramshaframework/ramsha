namespace Ramsha.Permissions.Contracts;

/// <summary>Counts newly created user and role grants.</summary>
public sealed record DefaultAdminPermissionSeedResult(int UserPermissionsAdded, int RolePermissionsAdded);
