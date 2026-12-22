namespace Ramsha.Identity.Shared;

/// <summary>
/// Localization keys for error messages emitted by the identity module.
/// </summary>
public static class IdentityMessageKeys
{
    /// <summary>Error key rejecting renaming of a system role.</summary>
    public const string ASystemRoleCannotBeRenamed = "Identity:Messages:ASystemRoleCannotBeRenamed";

    /// <summary>Error key requiring identity policy settings to be managed globally (<c>G</c>).</summary>
    public const string IdentityPoliciesCanOnlyBeManagedGloballyG = "Identity:Messages:IdentityPoliciesCanOnlyBeManagedGloballyG";

    /// <summary>Error key indicating an invalid identity policy setting value.</summary>
    public const string InvalidIdentityPolicyValueFor = "Identity:Messages:InvalidIdentityPolicyValueFor";

    /// <summary>Error key indicating no role matched the supplied identifier.</summary>
    public const string NoRoleFoundWithThisId = "Identity:Messages:NoRoleFoundWithThisId";

    /// <summary>Error key indicating no user matched the supplied identifier.</summary>
    public const string NoUserFoundWithThisId = "Identity:Messages:NoUserFoundWithThisId";

    /// <summary>Error key indicating no user exists with the supplied identifier.</summary>
    public const string NoUserWithThisId = "Identity:Messages:NoUserWithThisId";
}
