using Microsoft.Extensions.DependencyInjection;
using Ramsha.Common.Application;
using Ramsha.Identity.Contracts;

namespace Ramsha.Identity.Application;

/// <summary>Application customization without internal user/role relationship types.
/// Override an operation and call base to use the existing generic implementation.
/// Registered through Ramsha's property-injection service pipeline.</summary>
public abstract class RamshaIdentityRoleServiceBase<TDto, TCreateDto, TUpdateDto, TId>
    : RamshaService, IRamshaIdentityRoleService<TDto, TCreateDto, TUpdateDto, TId>, IIdentityServiceFacade
    where TId : IEquatable<TId>
    where TDto : RamshaIdentityRoleDto, new()
    where TCreateDto : CreateRamshaIdentityRoleDto, new()
    where TUpdateDto : UpdateRamshaIdentityRoleDto, new()
{
    /// <summary>Gets the underlying keyed role service implementation.</summary>
    protected virtual IRamshaIdentityRoleService<TDto, TCreateDto, TUpdateDto, TId> Implementation
        => ServiceProvider.GetRequiredKeyedService<IRamshaIdentityRoleService<TDto, TCreateDto, TUpdateDto, TId>>(IdentityServiceKeys.Role);

    /// <inheritdoc />
    public virtual Task<RamshaResult<TDto>> Get(TId id)
        => Implementation.Get(id);

    /// <inheritdoc />
    public virtual Task<RamshaResult<List<TDto>>> GetList()
        => Implementation.GetList();

    /// <inheritdoc />
    public virtual Task<RamshaResult<string>> Create(TCreateDto createDto)
        => Implementation.Create(createDto);

    /// <inheritdoc />
    public virtual Task<IRamshaResult> Update(TId id, TUpdateDto updateDto)
        => Implementation.Update(id, updateDto);

    /// <inheritdoc />
    public virtual Task<IRamshaResult> Delete(TId id)
        => Implementation.Delete(id);
}

/// <summary>Default DTO/Guid facade. Compatible with customized entity types
/// when the public DTO/key contract remains the default.</summary>
public class RamshaIdentityRoleService
    : RamshaIdentityRoleServiceBase<RamshaIdentityRoleDto, CreateRamshaIdentityRoleDto, UpdateRamshaIdentityRoleDto, Guid>,
      IRamshaIdentityRoleService
{
}

// The alias must dispatch to the selected public service (including legacy
// replacements), not bypass it by directly calling the default backend.
internal sealed class IdentityRoleServiceAlias : RamshaIdentityRoleService
{
    protected override IRamshaIdentityRoleService<RamshaIdentityRoleDto, CreateRamshaIdentityRoleDto, UpdateRamshaIdentityRoleDto, Guid> Implementation
        => ServiceProvider.GetRequiredService<IRamshaIdentityRoleService<RamshaIdentityRoleDto, CreateRamshaIdentityRoleDto, UpdateRamshaIdentityRoleDto, Guid>>();
}
