namespace Ramsha.Settings;

/// <summary>
/// Contributes setting and setting-group definitions to the application catalog during startup.
/// </summary>
public interface ISettingDefinitionProvider
{
    /// <summary>
    /// Registers or customizes setting definitions using <paramref name="context"/>.
    /// </summary>
    /// <param name="context">The setting definition context.</param>
    void Define(ISettingDefinitionContext context);
}
