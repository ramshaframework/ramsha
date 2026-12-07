using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Ramsha.Permissions.Shared;

namespace Ramsha.Permissions.Contracts;


public interface IPermissionsService
{
    Task<RamshaResult<PermissionInfo>> GetAsync(string permissionName, string providerName, string providerKey);
    Task<RamshaResult<List<PermissionInfo>>> GetAllAsync(string providerName, string providerKey);
    Task<IRamshaResult> AssignAsync(string permissionName, string providerName, string providerKey);
    Task<IRamshaResult> UpdateAsync(UpdatePermissionsRequest request, CancellationToken cancellationToken = default);
    Task<IRamshaResult> RevokeAsync(string permissionName, string providerName, string providerKey);
    Task<IReadOnlyList<PermissionProviderDto>> GetProvidersAsync(CancellationToken cancellationToken = default)
        => throw new NotSupportedException();
    Task<PermissionEditorDto> GetEditorAsync(string providerName, string providerKey, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();
    Task<IReadOnlyList<PermissionDefinitionDto>> GetDefinitionsAsync(CancellationToken cancellationToken = default);

}
