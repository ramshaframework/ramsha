namespace Ramsha.Identity.Shared;

/// <summary>Live global Identity roles. Never expands organization-scoped roles into global claims.</summary>
public sealed class RamshaIdentityDynamicClaimsOptions
{
    /// <summary>Gets or sets whether dynamic live role-claim replacement is enabled.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Empty applies to all authenticated identities. Set only for explicitly separated local schemes.
    /// A principal mixing selected and unselected authenticated identities is rejected rather than merged.</summary>
    public HashSet<string> AuthenticationTypes { get; } = new(StringComparer.Ordinal);

    /// <summary>Gets additional role claim type names stripped during dynamic claim refresh.</summary>
    public HashSet<string> AdditionalRoleClaimTypes { get; } = new(StringComparer.Ordinal);
}
