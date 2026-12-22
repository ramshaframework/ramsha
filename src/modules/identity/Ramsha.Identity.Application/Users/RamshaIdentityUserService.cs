using Ramsha.Common.Application;
using Ramsha.Identity.Contracts;
using Ramsha.Identity.Domain;
using Ramsha.Identity.Shared;

namespace Ramsha.Identity.Application;

/// <summary>Convenience user service specialization for <see cref="Guid"/> keys and default DTOs.</summary>
public class RamshaIdentityUserService<TUser>(
    RamshaIdentityUserManager<TUser> userManager,
    IIdentityUserRepository<TUser, Guid> repository)
    : RamshaIdentityUserService<TUser, Guid, RamshaIdentityUserDto, CreateRamshaIdentityUserDto, UpdateRamshaIdentityUserDto>(userManager, repository)
    where TUser : RamshaIdentityUser, new()
{
}

/// <summary>Convenience user service specialization for <see cref="Guid"/> keys and custom DTOs.</summary>
public class RamshaIdentityUserService<TUser, TDto, TCreateDto, TUpdateDto>(
    RamshaIdentityUserManager<TUser> userManager,
    IIdentityUserRepository<TUser, Guid> repository)
    : RamshaIdentityUserService<TUser, Guid, TDto, TCreateDto, TUpdateDto>(userManager, repository)
    where TUser : RamshaIdentityUser, new()
    where TCreateDto : CreateRamshaIdentityUserDto, new()
    where TUpdateDto : UpdateRamshaIdentityUserDto, new()
    where TDto : RamshaIdentityUserDto, new()
{
}

/// <summary>Convenience user service specialization for custom key type and default DTOs.</summary>
public class RamshaIdentityUserService<TUser, TId>(
    RamshaIdentityUserManager<TUser, TId> userManager,
    IIdentityUserRepository<TUser, TId> repository)
    : RamshaIdentityUserService<TUser, TId, RamshaIdentityUserDto, CreateRamshaIdentityUserDto, UpdateRamshaIdentityUserDto>(userManager, repository)
    where TId : IEquatable<TId>
    where TUser : RamshaIdentityUser<TId>, new()
{
}

/// <summary>Convenience user service specialization for custom key type and custom DTOs.</summary>
public class RamshaIdentityUserService<TUser, TId, TDto, TCreateDto, TUpdateDto>(
    RamshaIdentityUserManager<TUser, TId> userManager,
    IIdentityUserRepository<TUser, TId> repository)
    : RamshaIdentityUserService<TUser, RamshaIdentityRole<TId>, TId, RamshaIdentityUserRole<TId>, RamshaIdentityRoleClaim<TId>, RamshaIdentityUserClaim<TId>, RamshaIdentityUserLogin<TId>, RamshaIdentityUserToken<TId>, TDto, TCreateDto, TUpdateDto>(userManager, repository)
    where TId : IEquatable<TId>
    where TUser : RamshaIdentityUser<TId>, new()
    where TCreateDto : CreateRamshaIdentityUserDto, new()
    where TUpdateDto : UpdateRamshaIdentityUserDto, new()
    where TDto : RamshaIdentityUserDto, new()
{
}

/// <summary>
/// Full generic application service for managing identity users, global roles, passwords, email, username, and lockout.
/// </summary>
public class RamshaIdentityUserService<TUser, TRole, TId, TUserRole, TRoleClaim, TUserClaim, TUserLogin, TUserToken, TDto, TCreateDto, TUpdateDto>(
    RamshaIdentityUserManager<TUser, TRole, TId, TUserRole, TRoleClaim, TUserClaim, TUserLogin, TUserToken> userManager,
    IIdentityUserRepository<TUser, TId> repository)
    : RamshaService, IRamshaIdentityUserService<TDto, TCreateDto, TUpdateDto, TId>
    where TId : IEquatable<TId>
    where TUser : RamshaIdentityUser<TId, TUserClaim, TUserRole, TUserLogin, TUserToken>, new()
    where TUserClaim : RamshaIdentityUserClaim<TId>, new()
    where TUserRole : RamshaIdentityUserRole<TId>, new()
    where TUserLogin : RamshaIdentityUserLogin<TId>, new()
    where TUserToken : RamshaIdentityUserToken<TId>, new()
    where TRoleClaim : RamshaIdentityRoleClaim<TId>, new()
    where TRole : RamshaIdentityRole<TId, TUserRole, TRoleClaim>, new()
    where TDto : RamshaIdentityUserDto, new()
    where TCreateDto : CreateRamshaIdentityUserDto, new()
    where TUpdateDto : UpdateRamshaIdentityUserDto, new()
{
    /// <inheritdoc />
    public virtual async Task<RamshaResult<string>> Create(TCreateDto createDto)
    {
        return await UnitOfWork<RamshaResult<string>>(async () =>
        {
            var user = MapCreate(createDto);
            var identityResult = await userManager.CreateAsync(user, createDto.Password);
            if (!identityResult.Succeeded)
            {
                return identityResult.MapToRamshaError();
            }

            if (createDto.Roles is not null)
            {
                var roleResult = await userManager.AddToRolesAsync(user, createDto.Roles);
                if (!roleResult.Succeeded)
                {
                    return roleResult.MapToRamshaError();
                }
            }

            await userManager.AddToDefaultRoles(user);

            return user.Id.ToString()!;
        });
    }

    /// <summary>Maps a create DTO to a new user entity.</summary>
    protected virtual TUser MapCreate(TCreateDto createDto)
    {
        return new TUser()
        {
            Id = GenerateId(),
            UserName = createDto.Username,
            Email = createDto.Email,
            PhoneNumber = createDto.PhoneNumber
        };
    }

    /// <summary>Generates a new identifier for <typeparamref name="TId"/>.</summary>
    protected virtual TId GenerateId()
    {
        object id = Guid.NewGuid();

        if (typeof(TId) == typeof(Guid))
        {
            return (TId)id;
        }

        if (typeof(TId) == typeof(string))
        {
            return (TId)(object)id.ToString();
        }

        return default;
    }

    /// <summary>Applies update DTO changes to an existing user entity.</summary>
    protected virtual TUser MapUpdate(TUser user, TUpdateDto updateDto)
    {
        user.PhoneNumber = updateDto.PhoneNumber;
        return user;
    }

    /// <summary>Maps a user entity to its DTO representation.</summary>
    protected virtual TDto ToDto(TUser user)
    {
        return new TDto()
        {
            Id = user.Id.ToString(),
            UserName = user.UserName,
            Email = user.Email,
            EmailConfirmed = user.EmailConfirmed,
            PhoneNumber = user.PhoneNumber,
            PhoneNumberConfirmed = user.PhoneNumberConfirmed,
            LockoutEnabled = user.LockoutEnabled,
            LockoutEnd = user.LockoutEnd,
            IsLockedOut = user.LockoutEnabled && user.LockoutEnd.HasValue && user.LockoutEnd.Value > DateTimeOffset.UtcNow,
            AccessFailedCount = user.AccessFailedCount
        };
    }

    /// <inheritdoc />
    public virtual async Task<IRamshaResult> Delete(TId id)
    {
        return await UnitOfWork<IRamshaResult>(async () =>
        {
            var getUser = await userManager.GetByIdAsync(id);
            if (!getUser.Succeeded)
            {
                return getUser.Error!;
            }

            var result = await userManager.DeleteAsync(getUser.Value);
            if (!result.Succeeded)
            {
                return result.MapToRamshaError();
            }

            return Success();
        });
    }

    /// <inheritdoc />
    public virtual async Task<IRamshaResult> Update(TId id, TUpdateDto updateDto)
    {
        return await UnitOfWork<IRamshaResult>(async () =>
        {
            var getUser = await userManager.GetByIdAsync(id);
            if (!getUser.Succeeded)
            {
                return getUser.Error!;
            }

            var user = getUser.Value;
            user = MapUpdate(user, updateDto);
            var result = await userManager.UpdateAsync(user);
            if (!result.Succeeded)
            {
                return result.MapToRamshaError();
            }

            return Success();
        });
    }

    /// <inheritdoc />
    public virtual async Task<RamshaResult<TDto>> Get(TId id)
    {
        var user = await repository.FindAsync(id);
        if (user is null)
        {
            return NotFound().WithLocalizedMessage<RamshaIdentityResource>(IdentityMessageKeys.NoUserWithThisId);
        }

        return (await EnrichUsers([user])).Single();
    }

    /// <inheritdoc />
    public virtual async Task<RamshaResult<List<TDto>>> GetList()
    {
        var users = await repository.GetListAsync();
        return await EnrichUsers(users);
    }

    /// <inheritdoc />
    public virtual async Task<RamshaResult<PagedResultDto<TDto>>> QueryAsync(IdentityUserQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        query = query with { PageNumber = Math.Clamp(query.PageNumber, 1, int.MaxValue / 100), PageSize = Math.Clamp(query.PageSize, 1, 100) };
        var page = await repository.QueryDirectoryAsync(query, cancellationToken);
        return new PagedResultDto<TDto>(
            page.TotalCount,
            page.PageNumber,
            page.PageSize,
            await EnrichUsers(page.Items, cancellationToken));
    }

    private async Task<List<TDto>> EnrichUsers(IReadOnlyList<TUser> users, CancellationToken ct = default)
    {
        var roles = (await repository.GetRoleNamesAsync(users.Select(x => x.Id).Distinct().ToArray(), ct))
            .ToLookup(x => x.UserId, x => x.RoleName);
        var now = DateTimeOffset.UtcNow;
        return users.Select(user =>
        {
            var dto = ToDto(user);
            dto.IsLockedOut = user.LockoutEnabled && user.LockoutEnd.HasValue && user.LockoutEnd.Value > now;
            dto.Roles = roles[user.Id].Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray();
            return dto;
        }).ToList();
    }

    /// <inheritdoc />
    // role management
    public virtual async Task<IRamshaResult> AddToRoleAsync(TId id, string roleName)
    {
        return await UnitOfWork<IRamshaResult>(async () =>
        {
            var getUser = await userManager.GetByIdAsync(id);
            if (!getUser.Succeeded)
            {
                return getUser.Error!;
            }

            var result = await userManager.AddToRoleAsync(getUser.Value, roleName);
            if (!result.Succeeded)
            {
                return result.MapToRamshaError();
            }

            return Success();
        });
    }

    /// <inheritdoc />
    public virtual async Task<IRamshaResult> RemoveFromRoleAsync(TId id, string roleName)
    {
        var getUser = await userManager.GetByIdAsync(id);
        if (!getUser.Succeeded)
        {
            return getUser.Error!;
        }

        var result = await userManager.RemoveFromRoleAsync(getUser.Value, roleName);
        if (!result.Succeeded)
        {
            return result.MapToRamshaError();
        }

        return Success();
    }

    /// <inheritdoc />
    public virtual async Task<IRamshaResult> SetRolesAsync(TId id, IEnumerable<string> roleNames)
    {
        return await UnitOfWork<IRamshaResult>(async () =>
        {
            var getUser = await userManager.GetByIdAsync(id);
            if (!getUser.Succeeded)
            {
                return getUser.Error!;
            }

            var result = await userManager.SetRolesAsync(getUser.Value, roleNames);
            if (!result.Succeeded)
            {
                return result.MapToRamshaError();
            }

            return Success();
        });
    }

    /// <inheritdoc />
    public virtual async Task<RamshaResult<List<string>>> GetRolesAsync(TId id)
    {
        return await UnitOfWork<RamshaResult<List<string>>>(async () =>
        {
            var getUser = await userManager.GetByIdAsync(id);
            if (!getUser.Succeeded)
            {
                return getUser.Error!;
            }

            var roles = await userManager.GetRolesAsync(getUser.Value);
            return roles.ToList();
        });
    }

    /// <inheritdoc />
    // password management
    public virtual async Task<IRamshaResult> ChangePasswordAsync(TId id, string oldPassword, string newPassword)
    {
        var getUser = await userManager.GetByIdAsync(id);
        if (!getUser.Succeeded)
        {
            return getUser.Error!;
        }

        var result = await userManager.ChangePasswordAsync(getUser.Value, oldPassword, newPassword);
        if (!result.Succeeded)
        {
            return result.MapToRamshaError();
        }

        return Success();
    }

    /// <inheritdoc />
    public virtual async Task<IRamshaResult> SetPasswordAsync(TId id, string newPassword)
    {
        return await UnitOfWork<IRamshaResult>(async () =>
        {
            var getUser = await userManager.GetByIdAsync(id);
            if (!getUser.Succeeded)
            {
                return getUser.Error!;
            }

            var result = await userManager.SetPasswordAsync(getUser.Value, newPassword);
            if (!result.Succeeded)
            {
                return result.MapToRamshaError();
            }

            return Success();
        });
    }

    /// <inheritdoc />
    // email and username
    public virtual async Task<IRamshaResult> SetEmailAsync(TId id, string email)
    {
        return await UnitOfWork<IRamshaResult>(async () =>
        {
            var getUser = await userManager.GetByIdAsync(id);
            if (!getUser.Succeeded)
            {
                return getUser.Error!;
            }

            var result = await userManager.SetEmailAsync(getUser.Value, email);
            if (!result.Succeeded)
            {
                return result.MapToRamshaError();
            }

            return Success();
        });
    }

    /// <inheritdoc />
    public virtual async Task<IRamshaResult> SetUserNameAsync(TId id, string username)
    {
        return await UnitOfWork<IRamshaResult>(async () =>
        {
            var getUser = await userManager.GetByIdAsync(id);
            if (!getUser.Succeeded)
            {
                return getUser.Error!;
            }

            var result = await userManager.SetUserNameAsync(getUser.Value, username);
            if (!result.Succeeded)
            {
                return result.MapToRamshaError();
            }

            return Success();
        });
    }

    /// <inheritdoc />
    // lockout
    public virtual async Task<IRamshaResult> SetLockoutAsync(TId id, DateTimeOffset? end)
    {
        return await UnitOfWork<IRamshaResult>(async () =>
        {
            var getUser = await userManager.GetByIdAsync(id);
            if (!getUser.Succeeded)
            {
                return getUser.Error!;
            }

            var result = await userManager.SetLockoutEndDateAsync(getUser.Value, end);
            if (!result.Succeeded)
            {
                return result.MapToRamshaError();
            }

            return Success();
        });
    }

    /// <inheritdoc />
    public virtual Task<IRamshaResult> UnlockAsync(TId id)
        => SetLockoutAsync(id, null);
}
