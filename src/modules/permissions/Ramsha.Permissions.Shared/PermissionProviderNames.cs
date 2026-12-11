namespace Ramsha.Permissions.Shared;
/// <summary>
/// Canonical uppercase permission provider names used across Ramsha (U, R) and
/// ERP-scoped direct grants (UC, UCB).
/// </summary>
public static class PermissionProviderNames
{
    public const string User = "U";
    public const string Role = "R";
    public const string RoleCompany = "RC";
    public const string RoleCompanyBranch = "RCB";
    public const string UserCompany = "UC";
    public const string UserCompanyBranch = "UCB";
    public static readonly IReadOnlyList<string> StandardOrder =
    [
        User,
        Role,
        RoleCompany,
        RoleCompanyBranch,
        UserCompany,
        UserCompanyBranch
    ];
}
