using Ramsha.Localization.Abstractions;

namespace Ramsha.Settings;

/// <summary>
/// Fluent builder for configuring static items or a dynamic provider on a <see cref="SettingDefinition"/>.
/// </summary>
public sealed class SettingOptionsBuilder
{
    private readonly SettingDefinition _definition;
    private readonly SettingOptionsDefinition _options;

    internal SettingOptionsBuilder(SettingDefinition definition, SettingOptionsDefinition options)
        => (_definition, _options) = (definition, options);

    /// <summary>
    /// Adds a static option entry with optional plain-text display name and description.
    /// </summary>
    /// <typeparam name="T">The option value type.</typeparam>
    /// <param name="value">The stable scalar option value.</param>
    /// <param name="displayName">Optional display label.</param>
    /// <param name="description">Optional description text.</param>
    /// <param name="order">Sort order for display.</param>
    /// <param name="isEnabled">Whether the option may be selected.</param>
    /// <returns>This builder instance for chaining.</returns>
    public SettingOptionsBuilder Add<T>(
        T value,
        string? displayName = null,
        string? description = null,
        int order = 0,
        bool isEnabled = true)
        where T : notnull
    {
        if (_options.ProviderType is not null)
        {
            throw new InvalidOperationException("Static and dynamic options cannot be combined.");
        }

        _options.Items = [.. _options.Items, new SettingOption(value, displayName, description, order, isEnabled)];
        return this;
    }

    /// <summary>
    /// Adds a static option entry with localized display name and optional localized description.
    /// </summary>
    /// <typeparam name="T">The option value type.</typeparam>
    /// <param name="value">The stable scalar option value.</param>
    /// <param name="displayName">Deferred localizable display label.</param>
    /// <param name="description">Optional deferred localizable description.</param>
    /// <param name="order">Sort order for display.</param>
    /// <param name="isEnabled">Whether the option may be selected.</param>
    /// <returns>This builder instance for chaining.</returns>
    public SettingOptionsBuilder Add<T>(
        T value,
        ILocalizableString displayName,
        ILocalizableString? description = null,
        int order = 0,
        bool isEnabled = true)
        where T : notnull
    {
        Add(value, order: order, isEnabled: isEnabled);
        _options.Items =
        [
            .. _options.Items.Take(_options.Items.Count - 1),
            _options.Items[^1] with
            {
                LocalizableDisplayName = displayName,
                LocalizableDescription = description
            }
        ];
        return this;
    }

    /// <summary>
    /// Populates static options from the distinct members of <typeparamref name="TEnum"/>.
    /// </summary>
    /// <typeparam name="TEnum">The enum type supplying option values.</typeparam>
    /// <param name="displayName">Optional factory returning a localizable label per enum value.</param>
    /// <returns>This builder instance for chaining.</returns>
    public SettingOptionsBuilder FromEnum<TEnum>(Func<TEnum, ILocalizableString>? displayName = null)
        where TEnum : struct, Enum
    {
        var type = SettingOptionRules.ElementType(_definition);
        if (type != typeof(TEnum) && type != typeof(string))
        {
            throw new InvalidOperationException($"Setting '{_definition.Name}' must use {typeof(TEnum).Name} or string values.");
        }

        foreach (var value in Enum.GetValues<TEnum>().Distinct())
        {
            object stored = type == typeof(string) ? value.ToString() : value;
            if (displayName is null)
            {
                Add(stored, value.ToString());
            }
            else
            {
                Add(stored, displayName(value));
            }
        }

        return this;
    }

    /// <summary>
    /// Configures a dynamic <see cref="ISettingOptionsProvider"/> resolved from DI at runtime.
    /// </summary>
    /// <typeparam name="TProvider">The provider service type.</typeparam>
    /// <param name="sourceKey">Optional logical identifier for the dynamic source.</param>
    /// <returns>This builder instance for chaining.</returns>
    public SettingOptionsBuilder UseProvider<TProvider>(string? sourceKey = null)
        where TProvider : class, ISettingOptionsProvider
    {
        if (_options.Items.Count > 0)
        {
            throw new InvalidOperationException("Static and dynamic options cannot be combined.");
        }

        _options.ProviderType = typeof(TProvider);
        _options.SourceKey = sourceKey ?? typeof(TProvider).FullName ?? typeof(TProvider).Name;
        return this;
    }

    /// <summary>
    /// Configures whether the empty string is permitted for a single-option string setting.
    /// </summary>
    /// <param name="allow"><see langword="true"/> to permit empty string values.</param>
    /// <returns>This builder instance for chaining.</returns>
    public SettingOptionsBuilder AllowEmpty(bool allow = true)
    {
        _options.AllowEmpty = allow;
        return this;
    }

    /// <summary>
    /// Requests that up to <paramref name="limit"/> dynamic options be loaded inline into management metadata.
    /// </summary>
    /// <param name="limit">Maximum inline option count (1 to <see cref="SettingOptionRules.MaxPageSize"/>).</param>
    /// <returns>This builder instance for chaining.</returns>
    public SettingOptionsBuilder LoadInline(int limit = 50)
    {
        if (limit < 1 || limit > SettingOptionRules.MaxPageSize)
        {
            throw new ArgumentOutOfRangeException(nameof(limit));
        }

        _options.InlineLimit = limit;
        return this;
    }
}
