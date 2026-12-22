namespace Ramsha.Identity.Contracts;

/// <summary>Generic application service contract for managing identity users.</summary>
public interface IRamshaIdentityUserService<TDto, TCreateDto, TUpdateDto, TId> : IRamshaIdentityUserServiceBase
    where TDto : RamshaIdentityUserDto
    where TCreateDto : CreateRamshaIdentityUserDto
    where TUpdateDto : UpdateRamshaIdentityUserDto
{
    /// <summary>Gets a single user by identifier.</summary>
    Task<RamshaResult<TDto>> Get(TId id);

    /// <summary>Lists all users.</summary>
    Task<RamshaResult<List<TDto>>> GetList();

    /// <summary>Queries users with filtering and paging.</summary>
    Task<RamshaResult<PagedResultDto<TDto>>> QueryAsync(IdentityUserQuery query, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    /// <summary>Creates a new user and returns its identifier string.</summary>
    Task<RamshaResult<string>> Create(TCreateDto createDto);

    /// <summary>Updates mutable fields of an existing user.</summary>
    Task<IRamshaResult> Update(TId id, TUpdateDto updateDto);

    /// <summary>Deletes a user.</summary>
    Task<IRamshaResult> Delete(TId id);

    /// <summary>Assigns a global role to a user.</summary>
    Task<IRamshaResult> AddToRoleAsync(TId id, string roleName);

    /// <summary>Changes a user's password after verifying the old password.</summary>
    Task<IRamshaResult> ChangePasswordAsync(TId id, string oldPassword, string newPassword);

    /// <summary>Gets global role names assigned to a user.</summary>
    Task<RamshaResult<List<string>>> GetRolesAsync(TId id);

    /// <summary>Removes a global role from a user.</summary>
    Task<IRamshaResult> RemoveFromRoleAsync(TId id, string roleName);

    /// <summary>Updates a user's email address.</summary>
    Task<IRamshaResult> SetEmailAsync(TId id, string email);

    /// <summary>Sets or clears a user's lockout end timestamp.</summary>
    Task<IRamshaResult> SetLockoutAsync(TId id, DateTimeOffset? end);

    /// <summary>Administratively replaces a user's password.</summary>
    Task<IRamshaResult> SetPasswordAsync(TId id, string newPassword);

    /// <summary>Replaces a user's global role assignments.</summary>
    Task<IRamshaResult> SetRolesAsync(TId id, IEnumerable<string> roleNames);

    /// <summary>Updates a user's username.</summary>
    Task<IRamshaResult> SetUserNameAsync(TId id, string username);

    /// <summary>Unlocks a locked-out user.</summary>
    Task<IRamshaResult> UnlockAsync(TId id);
}

/// <summary>Marker interface shared by all generic identity user service contracts.</summary>
public interface IRamshaIdentityUserServiceBase;

/// <summary>Convenience contract for the default DTOs and Guid key.
/// Available only while that default contract is selected; entity types may still be customized.</summary>
public interface IRamshaIdentityUserService
    : IRamshaIdentityUserService<RamshaIdentityUserDto, CreateRamshaIdentityUserDto, UpdateRamshaIdentityUserDto, Guid>
{
}
