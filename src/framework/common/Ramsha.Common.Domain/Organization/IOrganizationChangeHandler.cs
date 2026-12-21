namespace Ramsha.Common.Domain;

/// <summary>
/// Optional notification after committed organization access/structure changes.
/// Null identifiers indicate broader changes. No permission-module dependency or grants.
/// </summary>
public interface IOrganizationChangeHandler
{
    /// <summary>Handles a committed organization access or structure change notification.</summary>
    Task OnChangedAsync(Guid? userId, Guid? companyId, CancellationToken cancellationToken = default);
}
