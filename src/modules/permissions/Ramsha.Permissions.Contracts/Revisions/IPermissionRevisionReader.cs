namespace Ramsha.Permissions.Contracts;

/// <summary>UI freshness token, not an authorization or session-revocation mechanism.</summary>
public interface IPermissionRevisionReader
{
    Task<string> GetRevisionAsync(Guid userId, Guid? companyId, CancellationToken cancellationToken = default);
}
