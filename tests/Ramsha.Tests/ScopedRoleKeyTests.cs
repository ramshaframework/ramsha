using Ramsha.Permissions.Shared;

namespace Ramsha.Tests;

public class ScopedRoleKeyTests
{
    [Theory]
    [InlineData("Accountant")]
    [InlineData("accountant")]
    [InlineData("محاسب|company:fake|branch:fake %:/")]
    public void Scoped_role_keys_roundtrip_exact_names_without_aliases(string name)
    {
        var company = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee"); var branch = Guid.NewGuid();
        var rc = ScopedPermissionKey.BuildRoleCompany(name, company);
        Assert.True(ScopedPermissionKey.TryParseRoleCompany(rc, out var role, out var c));
        Assert.Equal(name, role); Assert.Equal(company, c);
        var rcb = ScopedPermissionKey.BuildRoleCompanyBranch(name, company, branch);
        Assert.True(ScopedPermissionKey.TryParseRoleCompanyBranch(rcb, out role, out c, out var b));
        Assert.Equal((name, company, branch), (role, c, b));
        Assert.False(ScopedPermissionKey.TryParseRoleCompany(rcb, out _, out _));
        Assert.False(ScopedPermissionKey.TryParseRoleCompanyBranch(rc, out _, out _, out _));
        Assert.False(ScopedPermissionKey.TryParseRoleCompany(rc + "|extra:value", out _, out _));
        Assert.False(ScopedPermissionKey.TryParseRoleCompany(rc.Replace(company.ToString("D"), company.ToString("D").ToUpperInvariant()), out _, out _));
        Assert.False(ScopedPermissionKey.TryParseRoleCompanyBranch(rcb + " ", out _, out _, out _));
    }
}
