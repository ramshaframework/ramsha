namespace Ramsha.Permissions.Shared;

/// <summary>Branch override of the same user/role's company grant. Inherit removes
/// the local row; Deny suppresses only this chain, never other grant sources.</summary>
public enum PermissionOverrideState
{
    /// <summary>Inherit from the company-level baseline and remove any local override row.</summary>
    Inherit = 0,

    /// <summary>Explicitly allow the permission in this branch.</summary>
    Allow = 1,

    /// <summary>Explicitly deny the permission for this same user/role chain in this branch.</summary>
    Deny = 2
}
