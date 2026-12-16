namespace Ramsha.Identity.Shared;

/// <summary>Live global Identity roles. Never expands organization-scoped roles into global claims.</summary>
public sealed class RamshaIdentityDynamicClaimsOptions
{
    public bool Enabled { get; set; } = true;
    /// <summary>Empty applies to all authenticated identities. Set only for explicitly separated local schemes.
    /// A principal mixing selected and unselected authenticated identities is rejected rather than merged.</summary>
    public HashSet<string> AuthenticationTypes { get; } = new(StringComparer.Ordinal);
    public HashSet<string> AdditionalRoleClaimTypes { get; } = new(StringComparer.Ordinal);
}
