using Ramsha.Authorization;
using Ramsha.Common.Domain;
using Ramsha.Core;
using Ramsha.UnitOfWork.Abstractions;
using Ramsha.Permissions.Shared;

namespace Ramsha.Permissions.Domain;

public class PermissionManager(
    IPermissionRepository assignmentRepository,
    IPermissionDefinitionManager definitionManager,
    PermissionProviderResolversManager providerResolversManager)
     : RamshaDomainManager, IPermissionManager
{
    public async Task<List<PermissionInfo>> GetAllAsync(string providerName, string providerKey)
    {
        return await UnitOfWork(async () =>
         {
             var permissions = await definitionManager.GetPermissionsAsync();
             List<PermissionInfo> lines = [];

             foreach (var permission in permissions)
             {
                 lines.Add(await GetPermission(permission.Name, providerName, providerKey));
             }

             return lines;
         });
    }

    public async Task<PermissionInfo> GetAsync(string permissionName, string providerName, string providerKey)
    {
        return await UnitOfWork(async () =>
         {
             var permission = await definitionManager.GetPermissionAsync(permissionName);
             if (permission == null)
             {
                 return new PermissionInfo(permissionName, false);
             }

             return await GetPermission(permissionName, providerName, providerKey);
         });
    }



    private async Task<PermissionInfo> GetPermission(string permissionName, string providerName, string providerKey)
    {

        var assignment = await assignmentRepository
     .FindAsync(x =>
      x.Name == permissionName &&
      x.ProviderName == providerName &&
      x.ProviderKey == providerKey);

        return new PermissionInfo(permissionName, assignment is null ? false : true);
    }


    public async Task<IRamshaResult> AssignAsync(string name, string providerName, string providerKey)
    {
        return await UnitOfWork<IRamshaResult>(async () =>
          {
              var permission = await definitionManager.GetPermissionAsync(name);

              if (permission is null)
              {
                  return NotFound(message: $"no permission exist with this name: {name}");
              }

              var exist = await assignmentRepository.FindAsync(x => x.Name == name && x.ProviderKey == providerKey && x.ProviderName == providerName);


              if (exist is null)
              {
                  var assignment = new Permission
                  {
                      Id = Guid.NewGuid(),
                      ProviderName = providerName,
                      Name = name,
                      ProviderKey = providerKey
                  };
                  await assignmentRepository.AddAsync(assignment);
              }

              return Success();
          });
    }

    /// <summary>
    /// Applies desired direct assignments in an independent transaction. Permissions
    /// omitted from the batch are unchanged; repeating a batch is idempotent.
    /// </summary>
    public async Task<IRamshaResult> UpdateAsync(string providerName, string providerKey,
        IReadOnlyList<PermissionInput> permissions, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(providerName) || string.IsNullOrWhiteSpace(providerKey))
            return Invalid(message: "Provider name and key are required.");
        if (permissions is null || permissions.Count == 0 || permissions.Count > 1000)
            return Invalid(message: "Send between 1 and 1000 permissions.");

        // Snapshot caller-owned input, and validate the entire batch before any writes.
        var inputs = permissions.ToArray();
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var input in inputs)
        {
            if (input is null || string.IsNullOrWhiteSpace(input.Name))
                return Invalid(message: "Every permission must have a name.");
            if (!names.Add(input.Name))
                return Invalid(message: $"Duplicate permission: {input.Name}");
        }

        if (!providerResolversManager.PermissionResolvers.Any(provider => provider.GetProviderName() == providerName))
            return Invalid(message: $"Unknown permission provider: {providerName}");

        foreach (var input in inputs)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var definition = await definitionManager.GetPermissionAsync(input.Name);
            if (definition is null)
                return NotFound(message: $"No permission exists with this name: {input.Name}");
            if (input.IsEnabled && definition.Providers.Count > 0 && !definition.Providers.Contains(providerName))
                return Forbidden(message: $"Permission {input.Name} is not available for provider {providerName}.");
        }

        // Do not join an already-active, possibly non-transactional UoW. The bulk
        // operation owns its transaction and rolls back on write/save/commit failure.
        using var uow = UnitOfWorkManager.Begin(new UnitOfWorkOptions { IsTransactional = true }, requiresNew: true);
        try
        {
            var existing = await assignmentRepository.GetListAsync(
                p => p.ProviderName == providerName && p.ProviderKey == providerKey && names.Contains(p.Name),
                cancellationToken: cancellationToken);
            var byName = existing.ToLookup(p => p.Name, StringComparer.Ordinal);

            foreach (var input in inputs)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (input.IsEnabled)
                {
                    if (!byName.Contains(input.Name))
                    {
                        await assignmentRepository.AddAsync(new Permission
                        {
                            Id = Guid.NewGuid(),
                            Name = input.Name,
                            ProviderName = providerName,
                            ProviderKey = providerKey
                        }, cancellationToken: cancellationToken);
                    }
                }
                else if (byName.Contains(input.Name))
                {
                    // Remove all matches, including any legacy duplicate rows.
                    await assignmentRepository.DeleteRangeAsync(byName[input.Name], cancellationToken: cancellationToken);
                }
            }

            await uow.CompleteAsync(cancellationToken);
            return Success();
        }
        catch
        {
            await uow.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task<IRamshaResult> RevokeAsync(string name, string providerName, string providerKey)
    {
        return await UnitOfWork<IRamshaResult>(async () =>
          {
              var permission = await definitionManager.GetPermissionAsync(name);

              if (permission is null)
              {
                  return NotFound(message: $"no permission exist with this name: {name}");
              }

              var exist = await assignmentRepository.FindAsync(x => x.Name == name && x.ProviderKey == providerKey && x.ProviderName == providerName);

              if (exist is not null)
              {
                  await assignmentRepository.DeleteAsync(exist);
              }

              return Success();
          });
    }
}
