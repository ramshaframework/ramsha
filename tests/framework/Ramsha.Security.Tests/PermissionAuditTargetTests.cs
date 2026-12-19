using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Shared;

namespace Ramsha.Tests;

public class PermissionAuditTargetTests
{
    [Theory]
    [InlineData("U")]
    [InlineData("R")]
    [InlineData("UC")]
    [InlineData("UCB")]
    [InlineData("RC")]
    [InlineData("RCB")]
    public void Audit_target_factory_preserves_all_standard_scope_keys_and_exact_role_names(string provider)
    {
        var user = Guid.NewGuid(); var company = Guid.NewGuid(); var branch = Guid.NewGuid();
        const string role = "Exact:RoleName";
        var key = provider switch
        {
            "U" => ScopedPermissionKey.BuildUser(user),
            "R" => role,
            "UC" => ScopedPermissionKey.BuildUserCompany(user, company),
            "UCB" => ScopedPermissionKey.BuildUserCompanyBranch(user, company, branch),
            "RC" => ScopedPermissionKey.BuildRoleCompany(role, company),
            _ => ScopedPermissionKey.BuildRoleCompanyBranch(role, company, branch)
        };
        var entry = PermissionAuditEntry.FromTarget("Permission.Test", provider, key, null, false, "Denied", "message");
        Assert.Equal(provider.StartsWith("U") ? user : (Guid?)null, entry.TargetUserId);
        Assert.Equal(provider.StartsWith("R") ? role : null, entry.TargetRoleName);
        Assert.Equal(provider.Contains('C') ? company : (Guid?)null, entry.CompanyId);
        Assert.Equal(provider.EndsWith('B') ? branch : (Guid?)null, entry.BranchId);
        Assert.Null(entry.TargetRoleId); Assert.False(entry.Succeeded); Assert.Equal("Denied", entry.ErrorCode);
    }

    [Fact]
    public void Malformed_audit_scope_never_invents_organization_membership()
    {
        var entry = PermissionAuditEntry.FromTarget("Permission.Test", "UCB", "invalid-key", null, false);
        Assert.Null(entry.TargetUserId); Assert.Null(entry.CompanyId); Assert.Null(entry.BranchId);
    }
}
