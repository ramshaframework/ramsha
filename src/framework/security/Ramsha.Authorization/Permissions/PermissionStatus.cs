namespace Ramsha.Authorization;

/// <summary>
/// Tri-state outcome returned by a permission value resolver or state store.
/// </summary>
public enum PermissionStatus
{
    /// <summary>No explicit grant or denial applies at this scope.</summary>
    None = 0,

    /// <summary>The permission is explicitly granted.</summary>
    Allow = 1,

    /// <summary>The permission is explicitly denied.</summary>
    Deny = 2
}
