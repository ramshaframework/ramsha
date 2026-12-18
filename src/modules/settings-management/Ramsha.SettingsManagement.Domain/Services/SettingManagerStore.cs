using Ramsha.SettingsManagement.Shared;
using System.Text.Json;
using Ramsha.Settings;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.SettingsManagement.Domain;

public interface ISettingManagerStore
{
    async Task<bool> HasValueAsync(SettingDefinition setting, string providerName, string? providerKey)
        => await GetValueAsync(setting, providerName, providerKey) is not null;
    Task<T?> GetValueAsync<T>(SettingDefinition setting, string providerName, string? providerKey);
    Task<object?> GetValueAsync(SettingDefinition setting, string providerName, string? providerKey);
    Task<List<SettingValue>> GetAllAsync(IEnumerable<SettingDefinition> definitions, string providerName, string? providerKey);
    Task SetAsync<T>(SettingDefinition setting, T? settingValue, string providerName, string? providerKey, bool replaceExist = true);
    Task SetAsync(SettingDefinition setting, string? jsonSettingValue, string providerName, string? providerKey, bool replaceExist = true);
    Task DeleteAsync(string settingName, string providerName, string? providerKey);
}

/// <summary>Optional batch support. Found keys reflect exact-scope presence. Redacted secrets remain present with null values.</summary>
public interface IBatchSettingManagerStore
{
    Task<IReadOnlyDictionary<string, object?>> GetValuesAsync(IReadOnlyList<SettingDefinition> definitions,
        string providerName, string? providerKey, bool includeSecretValues);
}

public class SettingManagerStore(ISettingRepository repository, IUnitOfWorkManager work, ISettingValueProtector protector,
    ISettingOptionsService? settingOptions, IEnumerable<ISettingValueValidator> validators,
    IEnumerable<ISettingChangeObserver>? observers = null) : ISettingManagerStore, IBatchSettingManagerStore
{
    public SettingManagerStore(ISettingRepository repository, IUnitOfWorkManager work, ISettingValueProtector protector,
        ISettingOptionsService? settingOptions, IEnumerable<ISettingValueValidator> validators)
        : this(repository, work, protector, settingOptions, validators, []) { }

    // Preserve the original constructor for directly constructed consumers.
    public SettingManagerStore(ISettingRepository repository, IUnitOfWorkManager work, ISettingValueProtector protector)
        : this(repository, work, protector, null, []) { }

    public SettingManagerStore(ISettingRepository repository, IUnitOfWorkManager work, ISettingValueProtector protector,
        ISettingOptionsService? settingOptions) : this(repository, work, protector, settingOptions, []) { }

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
        if (listeners.Length == 0) return;
        work.Current!.OnCompleted(async () =>
        {
            foreach (var listener in listeners) await listener.OnCommittedAsync(change);
        });
    }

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

    // Presence checks do not decrypt secrets or require the current encryption key ring.
    public async Task<bool> HasValueAsync(SettingDefinition def, string providerName, string? providerKey)
    {
        var key = providerKey ?? string.Empty;
        return await repository.FindAsync(x => x.Name == def.Name && x.ProviderName == providerName && x.ProviderKey == key) is not null;
    }

    public async Task<IReadOnlyDictionary<string, object?>> GetValuesAsync(IReadOnlyList<SettingDefinition> definitions,
        string providerName, string? providerKey, bool includeSecretValues)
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
                if (definition.IsEncrypted && !includeSecretValues) values.Add(row.Name, null);
                else
                {
                    var value = Read(definition, row.Value);
                    if (value is not null) values.Add(row.Name, value);
                }
            }
        }
        return values;
    }

    private object? Read(SettingDefinition definition, string? value)
    {
        if (value is null) return null;
        if (definition.IsEncrypted) value = protector.Unprotect(definition.Name, value);
        return SettingValues.Parse(value, definition);
    }

    public async Task<object?> GetValueAsync(SettingDefinition def, string providerName, string? providerKey)
    {
        var key = providerKey ?? string.Empty;
        var setting = await repository.FindAsync(x => x.Name == def.Name && x.ProviderName == providerName && x.ProviderKey == key);
        return Read(def, setting?.Value);
    }

    public async Task<T?> GetValueAsync<T>(SettingDefinition def, string providerName, string? providerKey)
    {
        SettingValues.CheckType<T>(def);
        var value = await GetValueAsync(def, providerName, providerKey);
        return value is null ? default : (T)value;
    }

    public async Task SetAsync(SettingDefinition def, string? jsonSettingValue, string providerName, string? providerKey, bool replaceExist = true)
    {
        SettingProviderScope.Validate(providerName, providerKey);
        if (def.Providers.Count > 0 && !def.Providers.Contains(providerName))
            throw new RamshaErrorException((RamshaResultStatus)400).WithLocalizedMessage<RamshaSettingsManagementResource>(SettingsManagementMessageKeys.ProviderIsNotAllowedForThisSetting);
        // A null value means restore inheritance: delete the exact override, never store a sentinel.
        var parsed = jsonSettingValue is null || jsonSettingValue.Trim() == "null" ? null : SettingValues.Parse(jsonSettingValue, def);
        await SettingValueValidation.ValidateAsync(def, parsed, providerName, providerKey,
            settingOptions ?? new SettingOptionsService(), validators);
        await Mutate(async () =>
        {
            var key = providerKey ?? string.Empty;
            var setting = await repository.FindAsync(x => x.Name == def.Name && x.ProviderName == providerName && x.ProviderKey == key);
            if (setting is not null && !replaceExist) return;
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
            if (def.IsEncrypted) value = protector.Protect(def.Name, value);
            if (setting is null)
                await repository.AddAsync(new Setting { Name = def.Name, ProviderName = providerName, ProviderKey = key, Value = value }, autoSave: false);
            else
            {
                setting.Value = value;
                setting.ConcurrencyStamp = Guid.NewGuid().ToString("N");
            }
            Notify(new(def.Name, providerName, providerKey, false, def.IsEncrypted ? null : SettingValues.Serialize(parsed, def)));
        });
    }

    public Task SetAsync<T>(SettingDefinition def, T? settingValue, string providerName, string? providerKey, bool replaceExist = true)
    {
        SettingValues.CheckType<T>(def);
        return SetAsync(def, SettingValues.Serialize(settingValue, def), providerName, providerKey, replaceExist);
    }
}
