using Ramsha.Settings;
using Ramsha.SettingsManagement.Shared;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.SettingsManagement.Domain;

/// <summary>
/// Persistence-backed store contract used by setting management resolvers and managers.
/// </summary>
public interface ISettingManagerStore
{
    /// <summary>Checks whether an exact override exists without decrypting secret values.</summary>
    async Task<bool> HasValueAsync(SettingDefinition setting, string providerName, string? providerKey)
        => await GetValueAsync(setting, providerName, providerKey) is not null;

    /// <summary>Gets a typed setting override value for the exact scope.</summary>
    Task<T?> GetValueAsync<T>(SettingDefinition setting, string providerName, string? providerKey);

    /// <summary>Gets an untyped setting override value for the exact scope.</summary>
    Task<object?> GetValueAsync(SettingDefinition setting, string providerName, string? providerKey);

    /// <summary>Gets values for all supplied definitions, falling back to definition defaults.</summary>
    Task<List<SettingValue>> GetAllAsync(IEnumerable<SettingDefinition> definitions, string providerName, string? providerKey);

    /// <summary>Sets a typed setting override value.</summary>
    Task SetAsync<T>(SettingDefinition setting, T? settingValue, string providerName, string? providerKey, bool replaceExist = true);

    /// <summary>Sets or deletes (when null) a JSON-serialized setting override value.</summary>
    Task SetAsync(SettingDefinition setting, string? jsonSettingValue, string providerName, string? providerKey, bool replaceExist = true);

    /// <summary>Deletes a setting override for the exact scope.</summary>
    Task DeleteAsync(string settingName, string providerName, string? providerKey);
}

/// <summary>
/// Optional batch support. Found keys reflect exact-scope presence. Redacted secrets remain present with null values.
/// </summary>
public interface IBatchSettingManagerStore
{
    /// <summary>Reads overrides for multiple definitions in chunks, optionally decrypting secrets.</summary>
    Task<IReadOnlyDictionary<string, object?>> GetValuesAsync(
        IReadOnlyList<SettingDefinition> definitions,
        string providerName,
        string? providerKey,
        bool includeSecretValues);
}

/// <summary>
/// Default <see cref="ISettingManagerStore"/> persisting overrides via <see cref="ISettingRepository"/>
/// with protection, validation, transactional flushing, and commit observers.
/// </summary>
public class SettingManagerStore(
    ISettingRepository repository,
    IUnitOfWorkManager work,
    ISettingValueProtector protector,
    ISettingOptionsService? settingOptions,
    IEnumerable<ISettingValueValidator> validators,
    IEnumerable<ISettingChangeObserver>? observers = null) : ISettingManagerStore, IBatchSettingManagerStore
{
    /// <summary>Initializes a new <see cref="SettingManagerStore"/> without change observers.</summary>
    public SettingManagerStore(
        ISettingRepository repository,
        IUnitOfWorkManager work,
        ISettingValueProtector protector,
        ISettingOptionsService? settingOptions,
        IEnumerable<ISettingValueValidator> validators)
        : this(repository, work, protector, settingOptions, validators, [])
    {
    }

    /// <summary>Initializes a new <see cref="SettingManagerStore"/> with default options and no validators.</summary>
    // Preserve the original constructor for directly constructed consumers.
    public SettingManagerStore(ISettingRepository repository, IUnitOfWorkManager work, ISettingValueProtector protector)
        : this(repository, work, protector, null, [])
    {
    }

    /// <summary>Initializes a new <see cref="SettingManagerStore"/> with an options service and no validators.</summary>
    public SettingManagerStore(
        ISettingRepository repository,
        IUnitOfWorkManager work,
        ISettingValueProtector protector,
        ISettingOptionsService? settingOptions)
        : this(repository, work, protector, settingOptions, [])
    {
    }

    // Begin a real UoW even in jobs/direct calls, and join an existing transaction when present.
    private async Task Mutate(Func<Task> action)
    {
        async Task Flush()
        {
            await action();
            await repository.FlushAsync();
            await work.Current!.SaveChangesAsync();
        }

        var options = new UnitOfWorkOptions { IsTransactional = true };
        if (work.Current is null && work.TryBeginReserved(RamshaUnitOfWorkReservationNames.ActionUnitOfWorkReservationName, options))
        {
            await Flush(); // The request middleware owns completion/rollback of its reservation.
            return;
        }

        using var unit = work.Begin(options);
        await Flush();
        await unit.CompleteAsync();
    }

    private void Notify(SettingChange change)
    {
        var listeners = observers?.ToArray() ?? [];
        if (listeners.Length == 0)
        {
            return;
        }

        work.Current!.OnCompleted(async () =>
        {
            foreach (var listener in listeners)
            {
                await listener.OnCommittedAsync(change);
            }
        });
    }

    /// <inheritdoc />
    public Task DeleteAsync(string settingName, string providerName, string? providerKey) => Mutate(async () =>
    {
        var key = providerKey ?? string.Empty;
        var setting = await repository.FindAsync(x => x.Name == settingName && x.ProviderName == providerName && x.ProviderKey == key);
        if (setting is not null)
        {
            await repository.DeleteAsync(setting, autoSave: false);
            Notify(new(settingName, providerName, providerKey, true, null));
        }
    });

    /// <inheritdoc />
    public async Task<List<SettingValue>> GetAllAsync(IEnumerable<SettingDefinition> definitions, string providerName, string? providerKey)
    {
        var key = providerKey ?? string.Empty;
        var rows = await repository.GetListAsync(x => x.ProviderName == providerName && x.ProviderKey == key);
        return definitions.Select(def =>
        {
            var row = rows.SingleOrDefault(r => r.Name == def.Name);
            return new SettingValue(def.Name, Read(def, row?.Value) ?? def.DefaultValue);
        }).ToList();
    }

    /// <inheritdoc />
    // Presence checks do not decrypt secrets or require the current encryption key ring.
    public async Task<bool> HasValueAsync(SettingDefinition def, string providerName, string? providerKey)
    {
        var key = providerKey ?? string.Empty;
        return await repository.FindAsync(x => x.Name == def.Name && x.ProviderName == providerName && x.ProviderKey == key) is not null;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<string, object?>> GetValuesAsync(
        IReadOnlyList<SettingDefinition> definitions,
        string providerName,
        string? providerKey,
        bool includeSecretValues)
    {
        var key = providerKey ?? string.Empty;
        var values = new Dictionary<string, object?>(StringComparer.Ordinal);
        var byName = definitions.ToDictionary(d => d.Name, StringComparer.Ordinal);
        foreach (var chunk in byName.Keys.Chunk(256))
        {
            var rows = await repository.GetListAsync(x => x.ProviderName == providerName && x.ProviderKey == key && chunk.Contains(x.Name));
            foreach (var row in rows)
            {
                var definition = byName[row.Name];
                // Do not decrypt secrets when invoked by management listings.
                if (definition.IsEncrypted && !includeSecretValues)
                {
                    values.Add(row.Name, null);
                }
                else
                {
                    var value = Read(definition, row.Value);
                    if (value is not null)
                    {
                        values.Add(row.Name, value);
                    }
                }
            }
        }

        return values;
    }

    private object? Read(SettingDefinition definition, string? value)
    {
        if (value is null)
        {
            return null;
        }

        if (definition.IsEncrypted)
        {
            value = protector.Unprotect(definition.Name, value);
        }

        return SettingValues.Parse(value, definition);
    }

    /// <inheritdoc />
    public async Task<object?> GetValueAsync(SettingDefinition def, string providerName, string? providerKey)
    {
        var key = providerKey ?? string.Empty;
        var setting = await repository.FindAsync(x => x.Name == def.Name && x.ProviderName == providerName && x.ProviderKey == key);
        return Read(def, setting?.Value);
    }

    /// <inheritdoc />
    public async Task<T?> GetValueAsync<T>(SettingDefinition def, string providerName, string? providerKey)
    {
        SettingValues.CheckType<T>(def);
        var value = await GetValueAsync(def, providerName, providerKey);
        return value is null ? default : (T)value;
    }

    /// <inheritdoc />
    public async Task SetAsync(SettingDefinition def, string? jsonSettingValue, string providerName, string? providerKey, bool replaceExist = true)
    {
        SettingProviderScope.Validate(providerName, providerKey);
        if (def.Providers.Count > 0 && !def.Providers.Contains(providerName))
        {
            throw new RamshaErrorException((RamshaResultStatus)400).WithLocalizedMessage<RamshaSettingsManagementResource>(SettingsManagementMessageKeys.ProviderIsNotAllowedForThisSetting);
        }

        // A null value means restore inheritance: delete the exact override, never store a sentinel.
        var parsed = jsonSettingValue is null || jsonSettingValue.Trim() == "null" ? null : SettingValues.Parse(jsonSettingValue, def);
        await SettingValueValidation.ValidateAsync(
            def,
            parsed,
            providerName,
            providerKey,
            settingOptions ?? new SettingOptionsService(),
            validators);
        await Mutate(async () =>
        {
            var key = providerKey ?? string.Empty;
            var setting = await repository.FindAsync(x => x.Name == def.Name && x.ProviderName == providerName && x.ProviderKey == key);
            if (setting is not null && !replaceExist)
            {
                return;
            }

            if (parsed is null)
            {
                if (setting is not null)
                {
                    await repository.DeleteAsync(setting, autoSave: false);
                    Notify(new(def.Name, providerName, providerKey, true, null));
                }

                return;
            }

            var value = SettingValues.Serialize(parsed, def);
            if (def.IsEncrypted)
            {
                value = protector.Protect(def.Name, value);
            }

            if (setting is null)
            {
                await repository.AddAsync(new Setting { Name = def.Name, ProviderName = providerName, ProviderKey = key, Value = value }, autoSave: false);
            }
            else
            {
                setting.Value = value;
                setting.ConcurrencyStamp = Guid.NewGuid().ToString("N");
            }

            Notify(new(def.Name, providerName, providerKey, false, def.IsEncrypted ? null : SettingValues.Serialize(parsed, def)));
        });
    }

    /// <inheritdoc />
    public Task SetAsync<T>(SettingDefinition def, T? settingValue, string providerName, string? providerKey, bool replaceExist = true)
    {
        SettingValues.CheckType<T>(def);
        return SetAsync(def, SettingValues.Serialize(settingValue, def), providerName, providerKey, replaceExist);
    }
}
