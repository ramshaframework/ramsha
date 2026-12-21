using System.Text.Json;

namespace Ramsha.Settings;

/// <summary>
/// Base class for <see cref="ISettingValueResolver"/> implementations.
/// </summary>
/// <param name="providerName">The unique logical provider name.</param>
public abstract class SettingValueResolver(string providerName) : ISettingValueResolver
{
    /// <inheritdoc />
    public string GetProviderName() => providerName;

    /// <inheritdoc />
    public abstract Task<T?> ResolveAsync<T>(SettingDefinition def);

    /// <inheritdoc />
    public virtual async Task<SettingResolution<T>> TryResolveAsync<T>(SettingDefinition def)
    {
        var value = await ResolveAsync<T>(def);
        return new(value is not null, value);
    }

    /// <summary>
    /// Deserializes a raw string value into <typeparamref name="T"/>, verifying it matches <paramref name="originalValueType"/>.
    /// </summary>
    /// <typeparam name="T">The expected target CLR type.</typeparam>
    /// <param name="raw">The raw string representation of the setting value.</param>
    /// <param name="originalValueType">The declared CLR type from the setting definition.</param>
    protected virtual T? Deserialize<T>(string raw, Type originalValueType)
    {
        var type = typeof(T);

        if (originalValueType != type)
        {
            throw new Exception("invalid setting type");
        }

        if (type.IsPrimitive || type == typeof(string) || type == typeof(decimal))
        {
            return (T)Convert.ChangeType(raw, type);
        }

        return JsonSerializer.Deserialize<T>(raw);
    }
}
