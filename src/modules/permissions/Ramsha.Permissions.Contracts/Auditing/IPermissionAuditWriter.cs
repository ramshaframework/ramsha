namespace Ramsha.Permissions.Contracts;

/// <summary>Trusted mutation-side audit port. Not a client-callable management operation.</summary>
public interface IPermissionAuditWriter
{
    /// <summary>Records a permission audit entry.</summary>
    Task RecordAsync(PermissionAuditEntry entry, CancellationToken cancellationToken = default);
}
