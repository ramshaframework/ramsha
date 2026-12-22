using Ramsha.Organization.Contracts;

namespace Ramsha.Organization.Domain;

/// <summary>
/// Database-side paging over explicit access rows or explicitly requested retained role assignees. No Identity dependency and no per-user queries.
/// Implementations must apply all filters before counting/paging and use stable ordering.
/// </summary>
public interface ICompanyMembershipReader
{
    /// <summary>Returns the total match count and paged user IDs for the company membership query.</summary>
    Task<CompanyMemberIdPage> GetPageAsync(Guid companyId, CompanyMemberQuery query, CancellationToken cancellationToken = default);
}

/// <summary>Paged result containing matching user identifiers and total row count.</summary>
public sealed record CompanyMemberIdPage(int TotalCount, IReadOnlyList<Guid> UserIds);
