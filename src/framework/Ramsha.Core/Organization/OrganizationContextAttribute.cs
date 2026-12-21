namespace Ramsha;

/// <summary>
/// Specifies the organization context scope required by an endpoint.
/// </summary>
public enum OrganizationContextRequirement
{
    /// <summary>No organization context required.</summary>
    None = 0,

    /// <summary>A validated company context is required.</summary>
    Company = 1,

    /// <summary>A validated company and branch context is required.</summary>
    Branch = 2
}

/// <summary>
/// Requires a validated organization selection before endpoint authorization.
/// Merely sending headers never establishes a trusted selection.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public sealed class OrganizationContextAttribute(OrganizationContextRequirement requirement) : Attribute
{
    /// <summary>Gets the required organization scope level.</summary>
    public OrganizationContextRequirement Requirement { get; } = requirement;
}
