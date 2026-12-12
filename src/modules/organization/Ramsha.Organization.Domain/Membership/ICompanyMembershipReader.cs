using Ramsha.Organization.Contracts;

namespace Ramsha.Organization.Domain;

/// <summary>Database-side paging over explicit access rows or explicitly requested retained role assignees. No Identity dependency and no per-user queries.
/// Implementations must apply all filters before counting/paging and use stable ordering.</summary>
public interface ICompanyMembershipReader
{
    Task<CompanyMemberIdPage> GetPageAsync(Guid companyId, CompanyMemberQuery query, CancellationToken cancellationToken = default);
}

public sealed record CompanyMemberIdPage(int TotalCount, IReadOnlyList<Guid> UserIds);
