namespace Ramsha.Permissions.Shared;

/// <summary>Branch override of the same user/role's company grant. Inherit removes
/// the local row; Deny suppresses only this chain, never other grant sources.</summary>
public enum PermissionOverrideState
{
    Inherit = 0,
    Allow = 1,
    Deny = 2
}
