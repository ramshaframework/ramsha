namespace Ramsha.Authorization;

/// <summary>
/// Contributes permission group and permission definitions to the application catalog.
/// </summary>
public interface IPermissionDefinitionProvider
{
    /// <summary>
    /// Registers or customizes permission definitions using <paramref name="context"/>.
    /// </summary>
    /// <param name="context">The permission definition context.</param>
    void Define(IPermissionDefinitionContext context);
}
