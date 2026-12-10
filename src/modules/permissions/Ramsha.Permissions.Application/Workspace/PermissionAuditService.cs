using System.Text.Json;
using Microsoft.Extensions.Logging;
using Ramsha.Common.Domain;
using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Domain;
using Ramsha.Security.Claims;
using Ramsha.UnitOfWork.Abstractions;
using static Ramsha.RamshaResults;
namespace Ramsha.Permissions.Application;
public sealed class PermissionAuditService(IPermissionAuditRepository repository, IUnitOfWorkManager work,
    IPrincipalAccessor principal, WorkspacePermissionManagementAuthorizer authorizer, IOrganizationScopeAccessValidator organization,
    ILogger<PermissionAuditService> logger) : IPermissionAuditService
{
    public async Task RecordAsync(PermissionAuditEntry entry, CancellationToken cancellationToken = default)
    {
        try
        {
            var actor = principal.Principal;
            using var unit = work.Begin(new UnitOfWorkOptions { IsTransactional = true }, requiresNew: true);
            await repository.AddAsync(new PermissionAuditLog(Guid.NewGuid(), DateTime.UtcNow,
                PrincipalUserIdHelper.TryGetAuthenticatedUserId(actor, out var id) ? id : null,
                PrincipalUserIdHelper.GetUserName(actor), entry.Operation, entry.ProviderName, entry.ProviderKey,
                entry.TargetUserId, entry.TargetRoleId, entry.TargetRoleName, entry.CompanyId, entry.BranchId,
                entry.Changes is null ? null : JsonSerializer.Serialize(entry.Changes), entry.Succeeded,
                entry.ErrorCode, entry.ErrorMessage is { Length: > 2000 } ? entry.ErrorMessage[..2000] : entry.ErrorMessage), cancellationToken: cancellationToken);
            await unit.CompleteAsync(cancellationToken);
        }
        catch (Exception ex) { logger.LogError(ex, "Unable to persist permission audit for {Operation}", entry.Operation); }
    }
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
