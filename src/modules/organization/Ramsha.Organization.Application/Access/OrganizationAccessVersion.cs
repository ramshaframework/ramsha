using System.Security.Cryptography;
using System.Text;
using Ramsha.Organization.Contracts;
using Ramsha.Organization.Domain;

namespace Ramsha.Organization.Application;

internal static class OrganizationAccessVersion
{
    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    // Preserve the existing company-membership preview/update token exactly.
    public static string ForCompany(BranchAccessMode? mode, bool global, IEnumerable<Guid> branches)
        => Hash($"{mode}:{global}:" + string.Join(",", branches.Distinct().OrderBy(x => x)));

    public static string ForUser(
        bool global,
        IEnumerable<UserCompanyAccess> memberships,
        IEnumerable<UserBranchAccess> branches,
        IEnumerable<OrganizationRoleAssignmentDto> roles)
        => Hash($"{global}:" + string.Join(";", memberships.OrderBy(x => x.CompanyId)
                .Select(x => $"{x.CompanyId}:{(int)x.BranchAccessMode}")) + "|" +
            string.Join(";", branches.OrderBy(x => x.CompanyId).ThenBy(x => x.BranchId)
                .Select(x => $"{x.CompanyId}:{x.BranchId}")) + "|" +
            string.Join(";", roles.OrderBy(x => x.Id).ThenBy(x => x.BranchId)
                .Select(x => FormattableString.Invariant($"{x.Id}:{x.RoleId}:{x.CompanyId}:{x.BranchId}:{x.IsActive}:{x.ExpiresAtUtc?.UtcTicks}"))));
}
