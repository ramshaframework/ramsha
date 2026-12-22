using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Ramsha.AspNetCore;
using Ramsha.Common.Domain;
using Ramsha.Organization.Shared;

namespace Ramsha.Organization.AspNetCore;

/// <summary>
/// Must run after routing/authentication and before authorization.
/// </summary>
public sealed class OrganizationContextMiddleware(RequestDelegate next)
{
    /// <summary>HTTP request header carrying the active company identifier.</summary>
    public const string CompanyHeader = "X-Company-Id";

    /// <summary>HTTP request header carrying the optional active branch identifier.</summary>
    public const string BranchHeader = "X-Branch-Id";

    /// <summary>Validates organization scope headers and sets <see cref="ICurrentOrganization"/> for the request lifetime.</summary>
    public async Task InvokeAsync(HttpContext http, ICurrentOrganization current, IOrganizationScopeAccessValidator access)
    {
        var endpoint = http.GetEndpoint();
        var requirement = endpoint?.Metadata.GetMetadata<OrganizationContextAttribute>()?.Requirement ?? OrganizationContextRequirement.None;
        if (endpoint?.Metadata.GetMetadata<IAllowAnonymous>() is not null || requirement == OrganizationContextRequirement.None)
        {
            // Ignore organization headers on explicitly global/pre-login endpoints.
            using var unscoped = current.Change(null);
            http.Features.Get<IRequestUnitOfWorkFeature>()?.AddCompletionScope(() => current.Change(null));
            await next(http);
            return;
        }

        if (http.User.Identities.Any(i => i.IsAuthenticated) != true ||
            !Guid.TryParse(http.User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId) || userId == Guid.Empty)
        {
            await Reject(http, 401, OrganizationMessageKeys.AuthenticationIsRequired);
            return;
        }

        if (!Read(http, CompanyHeader, out var companyId))
        {
            await Reject(http, 400, OrganizationMessageKeys.ASingleValidXCompanyIdIsRequired);
            return;
        }

        Guid? branchId = null;
        if (http.Request.Headers.ContainsKey(BranchHeader))
        {
            if (!Read(http, BranchHeader, out var parsed))
            {
                await Reject(http, 400, OrganizationMessageKeys.InvalidXBranchId);
                return;
            }

            branchId = parsed;
        }

        if (requirement == OrganizationContextRequirement.Branch && branchId is null)
        {
            await Reject(http, 400, OrganizationMessageKeys.BranchContextIsRequired);
            return;
        }

        // A branchless scope lets the branch filter read ALL company branches.
        // Selected-branches members must not acquire it merely by dropping a header.
        var allowed = branchId.HasValue
            ? await access.HasScopeAccessAsync(userId, companyId, branchId, http.RequestAborted)
            : await access.HasAllBranchesAccessAsync(userId, companyId, http.RequestAborted);
        if (!allowed)
        {
            await Reject(http, 403, OrganizationMessageKeys.OrganizationScopeAccessIsDenied);
            return;
        }

        using var scope = current.Change(companyId, branchId);
        // Completion belongs to the outer request middleware. Re-enter this exact,
        // authorized scope for every final save, local event, commit and callback;
        // never reparse headers or complete the unit from two different owners.
        http.Features.Get<IRequestUnitOfWorkFeature>()?.AddCompletionScope(() => current.Change(companyId, branchId));
        await next(http);
    }

    private static bool Read(HttpContext http, string name, out Guid id)
    {
        id = Guid.Empty;
        return http.Request.Headers.TryGetValue(name, out var values) && values.Count == 1 && Guid.TryParse(values[0], out id) && id != Guid.Empty;
    }

    private static Task Reject(HttpContext http, int status, string error)
    {
        http.Response.StatusCode = status;
        return http.Response.WriteAsJsonAsync(
            new { error = RamshaResults.Error((RamshaResultStatus)status).WithLocalizedMessage<RamshaOrganizationResource>(error).LocalizeForResponse(http).Message },
            http.RequestAborted);
    }
}
