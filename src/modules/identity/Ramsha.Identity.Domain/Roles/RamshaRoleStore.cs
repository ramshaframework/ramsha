using System.ComponentModel;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;

namespace Ramsha.Identity.Domain;

/// <summary>
/// Repository-backed ASP.NET Core Identity role and role-claim store.
/// </summary>
public class RamshaIdentityRoleStore<TRole, TId, TUserRole, TRoleClaim>(
    IIdentityRoleRepository<TRole, TId> roleRepository)
    : IRoleStore<TRole>, IRoleClaimStore<TRole>
    where TId : IEquatable<TId>
    where TUserRole : RamshaIdentityUserRole<TId>
    where TRoleClaim : RamshaIdentityRoleClaim<TId>, new()
    where TRole : RamshaIdentityRole<TId, TUserRole, TRoleClaim>
{
    /// <inheritdoc />
    public void Dispose()
    {
    }

    /// <inheritdoc />
    public async Task<IdentityResult> CreateAsync(TRole role, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (role == null)
        {
            throw new ArgumentNullException(nameof(role));
        }

        try
        {
            var result = await roleRepository.AddAsync(role);

            return result is not null ? IdentityResult.Success : IdentityResult.Failed();
        }
        catch (Exception ex)
        {
            return IdentityResult.Failed(new IdentityError[]
            {
                LocalizedIdentityError.Create(new IdentityError().Code, "Identity:Messages:OperationFailed", "The Identity operation could not be completed.")
            });
        }
    }

    /// <inheritdoc />
    public async Task<IdentityResult> DeleteAsync(TRole role, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (role == null)
        {
            throw new ArgumentNullException(nameof(role));
        }

        try
        {
            await roleRepository.DeleteAsync(role);

            return IdentityResult.Success;
        }
        catch (Exception ex)
        {
            return IdentityResult.Failed(new IdentityError[]
            {
                LocalizedIdentityError.Create(new IdentityError().Code, "Identity:Messages:OperationFailed", "The Identity operation could not be completed.")
            });
        }
    }

    /// <summary>Converts a string identifier into <typeparamref name="TId"/> using invariant type conversion.</summary>
    public virtual TId ConvertIdFromString(string id)
    {
        if (id == null)
        {
            return default;
        }

        return (TId)TypeDescriptor.GetConverter(typeof(TId)).ConvertFromInvariantString(id);
    }

    /// <inheritdoc />
    public async Task<TRole?> FindByIdAsync(string roleId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrEmpty(roleId))
        {
            throw new ArgumentNullException(nameof(roleId));
        }

        try
        {
            var result = await roleRepository.FindAsync(ConvertIdFromString(roleId), [r => r.Claims]);

            return result;
        }
        catch (Exception ex)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public async Task<TRole?> FindByNameAsync(string normalizedRoleName, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrEmpty(normalizedRoleName))
        {
            throw new ArgumentNullException(nameof(normalizedRoleName));
        }

        try
        {
            var result = await roleRepository.FindAsync(x => x.NormalizedName == normalizedRoleName, [r => r.Claims]);

            return result;
        }
        catch (Exception ex)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public async Task<string?> GetNormalizedRoleNameAsync(TRole role, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (role == null)
        {
            throw new ArgumentNullException(nameof(role));
        }

        return role.NormalizedName;
    }

    /// <inheritdoc />
    public async Task<string> GetRoleIdAsync(TRole role, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (role == null)
        {
            throw new ArgumentNullException(nameof(role));
        }

        if (role.Id.Equals(default))
        {
            return null;
        }

        return role.Id.ToString();
    }

    /// <inheritdoc />
    public async Task<string?> GetRoleNameAsync(TRole role, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (role == null)
        {
            throw new ArgumentNullException(nameof(role));
        }

        return role.Name;
    }

    /// <inheritdoc />
    public async Task SetNormalizedRoleNameAsync(TRole role, string? normalizedName, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (role == null)
        {
            throw new ArgumentNullException(nameof(role));
        }

        role.NormalizedName = normalizedName;
    }

    /// <inheritdoc />
    public async Task SetRoleNameAsync(TRole role, string? roleName, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (role == null)
        {
            throw new ArgumentNullException(nameof(role));
        }

        role.Name = roleName;
    }

    /// <inheritdoc />
    public async Task<IdentityResult> UpdateAsync(TRole role, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (role == null)
        {
            throw new ArgumentNullException(nameof(role));
        }

        return IdentityResult.Success;
    }

    /// <inheritdoc />
    public async Task<IList<Claim>> GetClaimsAsync(TRole role, CancellationToken cancellationToken = default(CancellationToken))
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (role == null)
        {
            throw new ArgumentNullException(nameof(role));
        }

        return role.Claims.Select(x => x.ToClaim()).ToList();
    }

    /// <inheritdoc />
    public async Task AddClaimAsync(TRole role, Claim claim, CancellationToken cancellationToken = default(CancellationToken))
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (role == null)
        {
            throw new ArgumentNullException(nameof(role));
        }

        role.AddClaim(claim);
    }

    /// <inheritdoc />
    public async Task RemoveClaimAsync(TRole role, Claim claim, CancellationToken cancellationToken = default(CancellationToken))
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (role == null)
        {
            throw new ArgumentNullException(nameof(role));
        }

        role.RemoveClaim(claim);
    }
}
