using System.Text.Json;
using Microsoft.Extensions.Logging;
using Ramsha.Common.Domain;
using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Domain;
using Ramsha.Security.Claims;
using Ramsha.UnitOfWork.Abstractions;
using static Ramsha.RamshaResults;
namespace Ramsha.Permissions.Application;
public sealed class PermissionAuditQueryService(IPermissionAuditRepository repository,
    WorkspacePermissionManagementAuthorizer authorizer, IOrganizationScopeAccessValidator organization) : IPermissionAuditQueryService
{
    public async Task<RamshaResult<IReadOnlyList<PermissionAuditLogDto>>> GetListAsync(PermissionAuditLogFilter filter, CancellationToken cancellationToken = default)
    {
        filter ??= new();
        var (actor, actorId) = await authorizer.RequireAuthenticatedActiveActorAsync(cancellationToken);
        var capabilities = await authorizer.EvaluateActorCapabilitiesAsync(actor, actorId, cancellationToken);
        if (!capabilities.CanReadCatalog) return Forbidden(message: "Permission audit access is denied.");
        var companies = new List<Guid>(); var branches = new List<Guid>();
        if (!capabilities.HasManageGlobal)
            foreach (var company in await organization.GetAccessibleCompaniesAsync(actorId, cancellationToken))
            {
                if (await authorizer.CanReadScopeAsync(actor, actorId, company.Id, null, cancellationToken)) companies.Add(company.Id);
                else foreach (var branch in await organization.GetAccessibleBranchesAsync(actorId, company.Id, cancellationToken))
                    if (await authorizer.CanReadScopeAsync(actor, actorId, company.Id, branch.Id, cancellationToken)) branches.Add(branch.Id);
            }
        // Authorization is part of the database predicate BEFORE Take/paging.
        var rows = await repository.GetRecentAsync(x =>
            (capabilities.HasManageGlobal || x.CompanyId != null && companies.Contains(x.CompanyId.Value) || x.BranchId != null && branches.Contains(x.BranchId.Value)) &&
            (filter.ProviderName == null || x.ProviderName == filter.ProviderName) &&
            (filter.TargetUserId == null || x.TargetUserId == filter.TargetUserId) &&
            (filter.TargetRoleId == null || x.TargetRoleId == filter.TargetRoleId) &&
            (filter.CompanyId == null || x.CompanyId == filter.CompanyId) &&
            (filter.BranchId == null || x.BranchId == filter.BranchId), 0, Math.Clamp(filter.Take, 1, 200), cancellationToken);
        return Success<IReadOnlyList<PermissionAuditLogDto>>(rows.Select(x => new PermissionAuditLogDto(x.Id, x.TimestampUtc, x.ActorUserId,
            x.ActorUserName, x.Operation, x.ProviderName, x.ProviderKey, x.TargetUserId, x.TargetRoleId, x.TargetRoleName,
            x.CompanyId, x.BranchId, x.ChangesJson, x.Succeeded, x.ErrorCode, x.ErrorMessage)).ToArray());
    }
}
