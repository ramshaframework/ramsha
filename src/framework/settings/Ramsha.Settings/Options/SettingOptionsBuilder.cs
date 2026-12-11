using Ramsha.Localization.Abstractions;

namespace Ramsha.Settings;

public sealed class SettingOptionsBuilder
{
    private readonly SettingDefinition definition;
    private readonly SettingOptionsDefinition options;
    internal SettingOptionsBuilder(SettingDefinition definition, SettingOptionsDefinition options)
        => (this.definition, this.options) = (definition, options);

    public SettingOptionsBuilder Add<T>(T value, string? displayName = null, string? description = null,
        int order = 0, bool isEnabled = true) where T : notnull
    {
        if (options.ProviderType is not null) throw new InvalidOperationException("Static and dynamic options cannot be combined.");
        options.Items = [.. options.Items, new SettingOption(value, displayName, description, order, isEnabled)];
        return this;
    }

    public SettingOptionsBuilder Add<T>(T value, ILocalizableString displayName,
        ILocalizableString? description = null, int order = 0, bool isEnabled = true) where T : notnull
    {
        Add(value, order: order, isEnabled: isEnabled);
        options.Items = [.. options.Items.Take(options.Items.Count - 1), options.Items[^1] with
            { LocalizableDisplayName = displayName, LocalizableDescription = description }];
        return this;
    }

    public SettingOptionsBuilder FromEnum<TEnum>(Func<TEnum, ILocalizableString>? displayName = null)
        where TEnum : struct, Enum
    {
        var type = SettingOptionRules.ElementType(definition);
        if (type != typeof(TEnum) && type != typeof(string))
            throw new InvalidOperationException($"Setting '{definition.Name}' must use {typeof(TEnum).Name} or string values.");
        foreach (var value in Enum.GetValues<TEnum>().Distinct())
        {
            object stored = type == typeof(string) ? value.ToString() : value;
            if (displayName is null) Add(stored, value.ToString());
            else Add(stored, displayName(value));
        }
        return this;
    }

    public SettingOptionsBuilder UseProvider<TProvider>(string? sourceKey = null)
        where TProvider : class, ISettingOptionsProvider
    {
        if (options.Items.Count > 0) throw new InvalidOperationException("Static and dynamic options cannot be combined.");
        options.ProviderType = typeof(TProvider);
        options.SourceKey = sourceKey ?? typeof(TProvider).FullName ?? typeof(TProvider).Name;
        return this;
    }

    public SettingOptionsBuilder AllowEmpty(bool allow = true)
    {
        options.AllowEmpty = allow;
        return this;
    }

    public SettingOptionsBuilder LoadInline(int limit = 50)
    {
        if (limit < 1 || limit > SettingOptionRules.MaxPageSize) throw new ArgumentOutOfRangeException(nameof(limit));
        options.InlineLimit = limit;
        return this;
    }
}
