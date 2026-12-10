namespace Ramsha;

public enum OrganizationContextRequirement { None = 0, Company = 1, Branch = 2 }

/// <summary>Requires a validated organization selection before endpoint authorization.
/// Merely sending headers never establishes a trusted selection.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public sealed class OrganizationContextAttribute(OrganizationContextRequirement requirement) : Attribute
{
    public OrganizationContextRequirement Requirement { get; } = requirement;
}
