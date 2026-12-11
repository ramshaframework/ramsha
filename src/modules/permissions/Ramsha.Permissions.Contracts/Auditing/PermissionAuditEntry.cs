using Ramsha.Permissions.Shared;

namespace Ramsha.Permissions.Contracts;

public sealed record PermissionAuditEntry(
    string Operation,
    string? ProviderName,
    string? ProviderKey,
    Guid? TargetUserId,
    Guid? TargetRoleId,
    string? TargetRoleName,
    Guid? CompanyId,
    Guid? BranchId,
    object? Changes,
    bool Succeeded,
    string? ErrorCode = null,
    string? ErrorMessage = null)
{
    /// <summary>Resolve audit scope from the exact assignment key, never from actor/session headers.</summary>
    public static PermissionAuditEntry FromTarget(string operation, string? providerName, string? providerKey,
        object? changes, bool succeeded, string? errorCode = null, string? errorMessage = null)
    {
        Guid? userId = null, companyId = null, branchId = null;
        string? roleName = null;
        if (!string.IsNullOrWhiteSpace(providerKey))
        {
            switch (providerName)
            {
                case PermissionProviderNames.User when ScopedPermissionKey.TryParseUser(providerKey, out var user28):
                    userId = user28; break;
                case PermissionProviderNames.Role:
                    roleName = providerKey; break;
                case PermissionProviderNames.UserCompany when ScopedPermissionKey.TryParseUserCompany(providerKey, out var user32, out var company32):
                    userId = user32; companyId = company32; break;
                case PermissionProviderNames.UserCompanyBranch when ScopedPermissionKey.TryParseUserCompanyBranch(providerKey, out var user34, out var company34, out var branch34):
                    userId = user34; companyId = company34; branchId = branch34; break;
                case PermissionProviderNames.RoleCompany when ScopedPermissionKey.TryParseRoleCompany(providerKey, out var role36, out var company36):
                    roleName = role36; companyId = company36; break;
                case PermissionProviderNames.RoleCompanyBranch when ScopedPermissionKey.TryParseRoleCompanyBranch(providerKey, out var role38, out var company38, out var branch38):
                    roleName = role38; companyId = company38; branchId = branch38; break;
            }
        }
        return new(operation, providerName, providerKey, userId, null, roleName, companyId, branchId, changes, succeeded, errorCode, errorMessage);
    }
}
