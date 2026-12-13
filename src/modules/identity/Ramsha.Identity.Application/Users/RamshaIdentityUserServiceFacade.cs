using Microsoft.Extensions.DependencyInjection;
using Ramsha.Common.Application;
using Ramsha.Identity.Contracts;

namespace Ramsha.Identity.Application;

/// <summary>Application customization without internal user/role relationship types.
/// Override an operation and call base to use the existing generic implementation.
/// Registered through Ramsha's property-injection service pipeline.</summary>
public abstract class RamshaIdentityUserServiceBase<TDto, TCreateDto, TUpdateDto, TId>
    : RamshaService, IRamshaIdentityUserService<TDto, TCreateDto, TUpdateDto, TId>, IIdentityServiceFacade
    where TId : IEquatable<TId>
    where TDto : RamshaIdentityUserDto, new()
    where TCreateDto : CreateRamshaIdentityUserDto, new()
    where TUpdateDto : UpdateRamshaIdentityUserDto, new()
{
    protected virtual IRamshaIdentityUserService<TDto, TCreateDto, TUpdateDto, TId> Implementation
        => ServiceProvider.GetRequiredKeyedService<IRamshaIdentityUserService<TDto, TCreateDto, TUpdateDto, TId>>(IdentityServiceKeys.User);

    public virtual Task<RamshaResult<TDto>> Get(TId id)
        => Implementation.Get(id);

    public virtual Task<RamshaResult<List<TDto>>> GetList()
        => Implementation.GetList();

    public virtual Task<RamshaResult<PagedResultDto<TDto>>> QueryAsync(IdentityUserQuery query, CancellationToken cancellationToken = default)
        => Implementation.QueryAsync(query, cancellationToken);

    public virtual Task<RamshaResult<string>> Create(TCreateDto createDto)
        => Implementation.Create(createDto);

    public virtual Task<IRamshaResult> Update(TId id, TUpdateDto updateDto)
        => Implementation.Update(id, updateDto);

    public virtual Task<IRamshaResult> Delete(TId id)
        => Implementation.Delete(id);

    public virtual Task<IRamshaResult> AddToRoleAsync(TId id, string roleName)
        => Implementation.AddToRoleAsync(id, roleName);

    public virtual Task<IRamshaResult> RemoveFromRoleAsync(TId id, string roleName)
        => Implementation.RemoveFromRoleAsync(id, roleName);

    public virtual Task<IRamshaResult> SetRolesAsync(TId id, IEnumerable<string> roleNames)
        => Implementation.SetRolesAsync(id, roleNames);

    public virtual Task<RamshaResult<List<string>>> GetRolesAsync(TId id)
        => Implementation.GetRolesAsync(id);

    public virtual Task<IRamshaResult> ChangePasswordAsync(TId id, string oldPassword, string newPassword)
        => Implementation.ChangePasswordAsync(id, oldPassword, newPassword);

    public virtual Task<IRamshaResult> SetPasswordAsync(TId id, string newPassword)
        => Implementation.SetPasswordAsync(id, newPassword);

    public virtual Task<IRamshaResult> SetEmailAsync(TId id, string email)
        => Implementation.SetEmailAsync(id, email);

    public virtual Task<IRamshaResult> SetUserNameAsync(TId id, string username)
        => Implementation.SetUserNameAsync(id, username);

    public virtual Task<IRamshaResult> SetLockoutAsync(TId id, DateTimeOffset? end)
        => Implementation.SetLockoutAsync(id, end);

    public virtual Task<IRamshaResult> UnlockAsync(TId id)
        => Implementation.UnlockAsync(id);

}

/// <summary>Default DTO/Guid facade. Compatible with customized entity types
/// when the public DTO/key contract remains the default.</summary>
public class RamshaIdentityUserService
    : RamshaIdentityUserServiceBase<RamshaIdentityUserDto, CreateRamshaIdentityUserDto, UpdateRamshaIdentityUserDto, Guid>,
      IRamshaIdentityUserService
{
}

// The alias must dispatch to the selected public service (including legacy
// replacements), not bypass it by directly calling the default backend.
internal sealed class IdentityUserServiceAlias : RamshaIdentityUserService
{
    protected override IRamshaIdentityUserService<RamshaIdentityUserDto, CreateRamshaIdentityUserDto, UpdateRamshaIdentityUserDto, Guid> Implementation
        => ServiceProvider.GetRequiredService<IRamshaIdentityUserService<RamshaIdentityUserDto, CreateRamshaIdentityUserDto, UpdateRamshaIdentityUserDto, Guid>>();
}
