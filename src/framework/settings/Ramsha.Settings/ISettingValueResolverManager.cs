namespace Ramsha.Settings;

/// <summary>
/// Exposes the ordered list of active <see cref="ISettingValueResolver"/> instances.
/// </summary>
public interface ISettingValueResolverManager
{
    /// <summary>
    /// Gets the ordered resolvers consulted when resolving a setting value.
    /// </summary>
    IReadOnlyList<ISettingValueResolver> Resolvers { get; }
}
