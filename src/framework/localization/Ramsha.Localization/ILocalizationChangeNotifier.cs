namespace Ramsha.Localization;

/// <summary>
/// Subscribes to change notifications for a localization resource hierarchy.
/// </summary>
public interface ILocalizationChangeNotifier
{
    /// <summary>
    /// Registers a callback to invoke when any resource in <paramref name="resourceHierarchy"/> changes.
    /// </summary>
    /// <param name="resourceHierarchy">The resource definitions to observe.</param>
    /// <param name="action">The asynchronous callback to execute on change.</param>
    Task OnChangeAsync(IReadOnlyList<ResourceDefinition> resourceHierarchy, Func<Task> action);
}
