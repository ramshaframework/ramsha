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
    [Fact]
    public void Length_prefixed_keys_reject_aliases_and_keep_maximum_Unicode_names_bounded()
    {
        var company = Guid.NewGuid(); var name = new string('م', 256);
        var key = ScopedPermissionKey.BuildRoleCompany(name, company);
        Assert.True(key.Length < 1000);
        Assert.True(ScopedPermissionKey.TryParseRoleCompany(key, out var parsed, out _)); Assert.Equal(name, parsed);
        Assert.False(ScopedPermissionKey.TryParseRoleCompany(key.Replace("role:256:", "role:0256:"), out _, out _));
        Assert.False(ScopedPermissionKey.TryParseRoleCompany("role:2147483647:x|company:" + company.ToString("D"), out _, out _));
    }
}
