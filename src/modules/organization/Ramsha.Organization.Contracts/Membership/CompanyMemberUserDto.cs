namespace Ramsha.Organization.Contracts;

/// <summary>
/// Public user metadata for member details and the candidate picker.
/// Independent of the internal user finder read model; contains no credentials or claims.
/// </summary>
public sealed record CompanyMemberUserDto(Guid Id, string? UserName, string? Email = null, bool IsLockedOut = false);
