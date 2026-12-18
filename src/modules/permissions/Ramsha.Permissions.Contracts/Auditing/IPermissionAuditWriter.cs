namespace Ramsha.Permissions.Contracts;

/// <summary>Trusted mutation-side audit port. Not a client-callable management operation.</summary>
public interface IPermissionAuditWriter
{
    Task RecordAsync(PermissionAuditEntry entry, CancellationToken cancellationToken = default);
}
