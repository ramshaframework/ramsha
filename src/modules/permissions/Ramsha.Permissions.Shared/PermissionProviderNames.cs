namespace Ramsha.Permissions.Shared;

/// <summary>
/// Canonical uppercase permission providers: global U/R, company UC/RC and exact-branch UCB/RCB.
/// </summary>
public static class PermissionProviderNames
{
    /// <summary>Global user provider code.</summary>
    public const string User = "U";

    /// <summary>Global shared role provider code.</summary>
    public const string Role = "R";

    /// <summary>Company-scoped role provider code.</summary>
    public const string RoleCompany = "RC";

    /// <summary>Branch-scoped role provider code.</summary>
    public const string RoleCompanyBranch = "RCB";

    /// <summary>Company-scoped user provider code.</summary>
    public const string UserCompany = "UC";

    /// <summary>Branch-scoped user provider code.</summary>
    public const string UserCompanyBranch = "UCB";

    /// <summary>Canonical ordering of built-in permission provider codes.</summary>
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
