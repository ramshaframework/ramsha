using System.Text.Json;
using Microsoft.Extensions.Logging;
using Ramsha.Common.Domain;
using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Domain;
using Ramsha.Security.Claims;
using Ramsha.UnitOfWork.Abstractions;
using static Ramsha.RamshaResults;
namespace Ramsha.Permissions.Application;
public sealed class PermissionAuditWriter(IPermissionAuditRepository repository, IUnitOfWorkManager work,
    IPrincipalAccessor principal, ILogger<PermissionAuditWriter> logger) : IPermissionAuditWriter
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
}
