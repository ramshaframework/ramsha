using Microsoft.Extensions.DependencyInjection;
using Ramsha.Authorization;
using Ramsha.Common.Domain;
using Ramsha.Permissions.Shared;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.Permissions.Domain;

/// <summary>
/// Default domain manager validating and persisting permission assignments and branch overrides.
/// </summary>
public class PermissionManager(
    IPermissionRepository assignmentRepository,
    IPermissionDefinitionManager definitionManager,
    PermissionProviderResolversManager providerResolversManager)
    : RamshaDomainManager, IPermissionManager
{
    /// <inheritdoc />
    public async Task<List<PermissionInfo>> GetAllAsync(string providerName, string providerKey)
    {
        return await UnitOfWork(async () =>
        {
            var permissions = await definitionManager.GetPermissionsAsync();
            var rows = await assignmentRepository.GetListAsync(
                p => p.ProviderName == providerName && p.ProviderKey == providerKey);
            var byName = rows.ToLookup(p => p.Name, StringComparer.Ordinal);
            var lines = permissions.Select(p => Info(p.Name, providerName, byName[p.Name])).ToList();

            return lines;
        });
    }

    /// <inheritdoc />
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
        var assignments = await assignmentRepository.GetListAsync(x =>
            x.Name == permissionName &&
            x.ProviderName == providerName &&
            x.ProviderKey == providerKey);

        return Info(permissionName, providerName, assignments);
    }

    private static PermissionInfo Info(string name, string provider, IEnumerable<Permission> rows)
    {
        var states = rows.ToArray();
        var denied = states.Any(p => p.IsDenied);
        var allowed = !denied && states.Length > 0;
        return new(name, allowed)
        {
            OverrideState = provider is PermissionProviderNames.RoleCompanyBranch or PermissionProviderNames.UserCompanyBranch
                ? denied ? PermissionOverrideState.Deny : allowed ? PermissionOverrideState.Allow : PermissionOverrideState.Inherit
                : null
        };
    }

    /// <inheritdoc />
    public Task<IRamshaResult> AssignAsync(string name, string providerName, string providerKey)
        => UpdateAsync(providerName, providerKey, [new(name, true)]);

    /// <summary>
    /// Applies desired direct assignments in an independent transaction. Permissions
    /// omitted from the batch are unchanged; repeating a batch is idempotent.
    /// </summary>
    public async Task<IRamshaResult> UpdateAsync(
        string providerName,
        string providerKey,
        IReadOnlyList<PermissionInput> permissions,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(providerName) || string.IsNullOrWhiteSpace(providerKey))
        {
            return Invalid().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.ProviderNameAndKeyAreRequired);
        }

        if (permissions is null || permissions.Count == 0 || permissions.Count > 1000)
        {
            return Invalid().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.SendBetween1And1000Permissions);
        }

        // Snapshot caller-owned input, and validate the entire batch before any writes.
        var inputs = permissions.ToArray();
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var input in inputs)
        {
            if (input is null || string.IsNullOrWhiteSpace(input.Name))
            {
                return Invalid().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.EveryPermissionMustHaveAName);
            }

            if (input.OverrideState is { } state &&
                (!Enum.IsDefined(state) ||
                 providerName is not (PermissionProviderNames.RoleCompanyBranch or PermissionProviderNames.UserCompanyBranch) ||
                 input.IsEnabled != (state == PermissionOverrideState.Allow)))
            {
                return Invalid().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.InvalidBranchOverride);
            }

            if (!names.Add(input.Name))
            {
                return Invalid().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.DuplicatePermission, input.Name);
            }
        }

        if (!providerResolversManager.PermissionResolvers.Any(provider => provider.GetProviderName() == providerName))
        {
            return Invalid().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.UnknownPermissionProvider, providerName);
        }

        foreach (var input in inputs)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var definition = await definitionManager.GetPermissionAsync(input.Name);
            if (definition is null)
            {
                return NotFound().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.NoPermissionExistsWithThisName, input.Name);
            }

            if (input.IsEnabled && definition.Providers.Count > 0 && !definition.Providers.Contains(providerName))
            {
                return Forbidden().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.PermissionIsNotAvailableForProvider, input.Name, providerName);
            }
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
                if (!input.RemovesDirectState)
                {
                    // Replace conflicting/duplicate legacy rows rather than allowing ambiguity.
                    var matches = byName[input.Name].ToArray();
                    if (matches.Length != 1 || matches[0].IsDenied != input.StoresDenial)
                    {
                        if (matches.Length > 0)
                        {
                            await assignmentRepository.DeleteRangeAsync(matches, cancellationToken: cancellationToken);
                        }

                        await assignmentRepository.AddAsync(
                            new Permission
                            {
                                Id = Guid.NewGuid(),
                                Name = input.Name,
                                IsDenied = input.StoresDenial,
                                ProviderName = providerName,
                                ProviderKey = providerKey
                            },
                            cancellationToken: cancellationToken);
                    }
                }
                else if (byName.Contains(input.Name))
                {
                    // Remove all matches, including any legacy duplicate rows.
                    await assignmentRepository.DeleteRangeAsync(byName[input.Name], cancellationToken: cancellationToken);
                }
            }

            var handler = ServiceProvider.GetService<IPermissionGrantChangeHandler>();
            if (handler is not null)
            {
                uow.OnCompleted(() => handler.OnCommittedAsync(new(providerName, providerKey, inputs), CancellationToken.None));
            }

            await uow.CompleteAsync(cancellationToken);
            return Success();
        }
        catch
        {
            if (!uow.IsCompleted)
            {
                await uow.RollbackAsync(CancellationToken.None);
            }

            throw;
        }
    }

    /// <inheritdoc />
    public Task<IRamshaResult> RevokeAsync(string name, string providerName, string providerKey)
        => UpdateAsync(providerName, providerKey, [new(name, false)]);
}
