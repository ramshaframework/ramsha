namespace Ramsha.Identity.Contracts;

/// <summary>Generic application service contract for managing identity roles.</summary>
public interface IRamshaIdentityRoleService<TDto, TCreateDto, TUpdateDto, TId> : IRamshaIdentityRoleServiceBase
    where TId : IEquatable<TId>
    where TCreateDto : CreateRamshaIdentityRoleDto
    where TUpdateDto : UpdateRamshaIdentityRoleDto
    where TDto : RamshaIdentityRoleDto
{
    /// <summary>Creates a new role and returns its identifier string.</summary>
    Task<RamshaResult<string>> Create(TCreateDto createDto);

    /// <summary>Updates an existing role.</summary>
    Task<IRamshaResult> Update(TId id, TUpdateDto updateDto);

    /// <summary>Deletes a non-system role.</summary>
    Task<IRamshaResult> Delete(TId id);

    /// <summary>Gets a single role by identifier.</summary>
    Task<RamshaResult<TDto>> Get(TId id);

    /// <summary>Lists all roles.</summary>
    Task<RamshaResult<List<TDto>>> GetList();
}

/// <summary>Marker interface shared by all generic identity role service contracts.</summary>
public interface IRamshaIdentityRoleServiceBase;

/// <summary>Convenience contract for the default DTOs and Guid key.
/// Available only while that default contract is selected; entity types may still be customized.</summary>
public interface IRamshaIdentityRoleService
    : IRamshaIdentityRoleService<RamshaIdentityRoleDto, CreateRamshaIdentityRoleDto, UpdateRamshaIdentityRoleDto, Guid>
{
}
