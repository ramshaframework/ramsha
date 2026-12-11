namespace Ramsha.Permissions.Shared;
/// <summary>
/// Canonical uppercase permission providers: global U/R, company UC/RC and exact-branch UCB/RCB.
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
