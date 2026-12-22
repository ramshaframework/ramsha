using Ramsha.Permissions.Shared;

namespace Ramsha.Permissions.Contracts;

/// <summary>Structured payload describing a permission management or assignment audit event.</summary>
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
    public static PermissionAuditEntry FromTarget(
        string operation,
        string? providerName,
        string? providerKey,
        object? changes,
        bool succeeded,
        string? errorCode = null,
        string? errorMessage = null)
    {
        Guid? userId = null, companyId = null, branchId = null;
        string? roleName = null;
        if (!string.IsNullOrWhiteSpace(providerKey))
        {
            switch (providerName)
            {
                case PermissionProviderNames.User when ScopedPermissionKey.TryParseUser(providerKey, out var user):
                    userId = user;
                    break;
                case PermissionProviderNames.Role:
                    roleName = providerKey;
                    break;
                case PermissionProviderNames.UserCompany when ScopedPermissionKey.TryParseUserCompany(providerKey, out var companyUser, out var userCompany):
                    userId = companyUser;
                    companyId = userCompany;
                    break;
                case PermissionProviderNames.UserCompanyBranch when ScopedPermissionKey.TryParseUserCompanyBranch(providerKey, out var branchUser, out var userBranchCompany, out var userBranch):
                    userId = branchUser;
                    companyId = userBranchCompany;
                    branchId = userBranch;
                    break;
                case PermissionProviderNames.RoleCompany when ScopedPermissionKey.TryParseRoleCompany(providerKey, out var companyRole, out var roleCompany):
                    roleName = companyRole;
                    companyId = roleCompany;
                    break;
                case PermissionProviderNames.RoleCompanyBranch when ScopedPermissionKey.TryParseRoleCompanyBranch(providerKey, out var branchRole, out var roleBranchCompany, out var roleBranch):
                    roleName = branchRole;
                    companyId = roleBranchCompany;
                    branchId = roleBranch;
                    break;
            }
        }

        return new(operation, providerName, providerKey, userId, null, roleName, companyId, branchId, changes, succeeded, errorCode, errorMessage);
    }
}
