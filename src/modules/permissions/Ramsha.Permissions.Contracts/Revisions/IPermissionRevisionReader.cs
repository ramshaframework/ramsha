namespace Ramsha.Permissions.Contracts;

/// <summary>UI freshness token, not an authorization or session-revocation mechanism.</summary>
public interface IPermissionRevisionReader
{
    /// <summary>Returns the current composite revision token for the user and optional company scope.</summary>
    Task<string> GetRevisionAsync(Guid userId, Guid? companyId, CancellationToken cancellationToken = default);
}
