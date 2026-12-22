namespace Ramsha.Organization.Contracts;

/// <summary>
/// Public metadata for selecting a shared role definition, not a company-owned role.
/// Independent of the internal role finder read model.
/// </summary>
public sealed record CompanyRoleOptionDto(Guid Id, string? Name, bool IsDefault = false, bool IsSystem = false);
