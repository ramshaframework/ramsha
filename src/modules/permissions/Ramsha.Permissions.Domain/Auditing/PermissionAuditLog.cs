using Ramsha.Common.Domain;

namespace Ramsha.Permissions.Domain;

/// <summary>
/// Durable ERP audit trail for permission grants/revocations, role renames/deletes,
/// and scoped user role assignments. Success entries are recorded only after persistence commits.
/// </summary>
public sealed class PermissionAuditLog : Entity<Guid>
{
    private PermissionAuditLog()
    {
    }

    /// <summary>Creates a new permission audit log record.</summary>
    public PermissionAuditLog(
        Guid id,
        DateTime timestampUtc,
        Guid? actorUserId,
        string? actorUserName,
        string operation,
        string? providerName,
        string? providerKey,
        Guid? targetUserId,
        Guid? targetRoleId,
        string? targetRoleName,
        Guid? companyId,
        Guid? branchId,
        string? changesJson,
        bool succeeded,
        string? errorCode,
        string? errorMessage)
    {
        Id = id == Guid.Empty ? Guid.NewGuid() : id;
        TimestampUtc = timestampUtc.Kind == DateTimeKind.Utc
            ? timestampUtc
            : DateTime.SpecifyKind(timestampUtc.ToUniversalTime(), DateTimeKind.Utc);
        ActorUserId = actorUserId;
        ActorUserName = actorUserName;
        Operation = operation;
        ProviderName = providerName;
        ProviderKey = providerKey;
        TargetUserId = targetUserId;
        TargetRoleId = targetRoleId;
        TargetRoleName = targetRoleName;
        CompanyId = companyId;
        BranchId = branchId;
        ChangesJson = changesJson;
        Succeeded = succeeded;
        ErrorCode = errorCode;
        ErrorMessage = errorMessage;
    }

    /// <summary>Gets the UTC timestamp when the audit entry was recorded.</summary>
    public DateTime TimestampUtc { get; private set; }

    /// <summary>Gets the optional acting user identifier.</summary>
    public Guid? ActorUserId { get; private set; }

    /// <summary>Gets the optional acting user name.</summary>
    public string? ActorUserName { get; private set; }

    /// <summary>Gets the audited operation name.</summary>
    public string Operation { get; private set; } = string.Empty;

    /// <summary>Gets the optional target provider code.</summary>
    public string? ProviderName { get; private set; }

    /// <summary>Gets the optional target provider key.</summary>
    public string? ProviderKey { get; private set; }

    /// <summary>Gets the optional target user identifier.</summary>
    public Guid? TargetUserId { get; private set; }

    /// <summary>Gets the optional target role identifier.</summary>
    public Guid? TargetRoleId { get; private set; }

    /// <summary>Gets the optional target role name.</summary>
    public string? TargetRoleName { get; private set; }

    /// <summary>Gets the optional target company identifier.</summary>
    public Guid? CompanyId { get; private set; }

    /// <summary>Gets the optional target branch identifier.</summary>
    public Guid? BranchId { get; private set; }

    /// <summary>Gets the serialized change payload JSON, if any.</summary>
    public string? ChangesJson { get; private set; }

    /// <summary>Gets a value indicating whether the operation succeeded.</summary>
    public bool Succeeded { get; private set; }

    /// <summary>Gets the optional failure error code.</summary>
    public string? ErrorCode { get; private set; }

    /// <summary>Gets the optional failure error message.</summary>
    public string? ErrorMessage { get; private set; }
}
