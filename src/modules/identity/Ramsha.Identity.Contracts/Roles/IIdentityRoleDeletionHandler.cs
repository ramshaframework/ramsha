namespace Ramsha.Identity.Contracts;

/// <summary>Optional dependent cleanup, executed inside the owning RoleManager delete transaction. Throw to roll back the whole deletion.</summary>
public interface IIdentityRoleDeletionHandler<TId> where TId : IEquatable<TId>
{
    /// <summary>Executes cleanup logic before <paramref name="roleId"/> deletion commits.</summary>
    Task OnDeletingAsync(TId roleId, CancellationToken cancellationToken = default);
}
