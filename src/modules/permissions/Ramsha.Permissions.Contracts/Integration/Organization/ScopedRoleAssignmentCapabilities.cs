namespace Ramsha.Permissions.Contracts;

/// <summary>Permission management capabilities for scoped role-assignment operations.</summary>
public sealed record ScopedRoleAssignmentCapabilities(bool HasManageGlobal, bool CanReadCatalog);
