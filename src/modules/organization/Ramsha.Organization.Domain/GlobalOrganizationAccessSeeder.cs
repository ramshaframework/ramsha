using Ramsha.Common.Domain;
using Ramsha.UnitOfWork.Abstractions;
namespace Ramsha.Organization.Domain;

/// <summary>Explicit trusted bootstrap API; never runs automatically or creates users/secrets.</summary>
public class GlobalOrganizationAccessSeeder(IRepository<GlobalOrganizationAccess> repository,
    IUserExistenceChecker users, IUnitOfWorkManager work, IPermissionRevisionInvalidator revisions) : IGlobalOrganizationAccessSeeder
{
    public async Task<bool> EnsureGlobalAccessAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty || !await users.ExistsAsync(userId, cancellationToken)) return false;
        using var unit = work.Begin(new UnitOfWorkOptions { IsTransactional = true }, requiresNew: work.Current?.Options.IsTransactional != true);
        if (await repository.AnyAsync(x => x.UserId == userId, cancellationToken)) return false;
        await repository.AddAsync(new GlobalOrganizationAccess(userId), cancellationToken: cancellationToken);
        unit.OnCompleted(() => revisions.BumpUserAsync(userId, CancellationToken.None));
        await unit.CompleteAsync(cancellationToken);
        return true;
    }
}
