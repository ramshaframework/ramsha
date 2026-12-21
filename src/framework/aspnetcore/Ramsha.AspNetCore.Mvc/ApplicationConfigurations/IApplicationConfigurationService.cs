namespace Ramsha.AspNetCore.Mvc;

/// <summary>
/// Builds the client bootstrap configuration document returned by <see cref="ApplicationConfigurationController"/>.
/// </summary>
public interface IApplicationConfigurationService
{
    /// <summary>
    /// Retrieves the bootstrap configuration for the current caller.
    /// </summary>
    Task<RamshaResult<RamshaApplicationConfiguration>> GetAsync(string? culture = null, bool includeLocalizationResources = false);
}

/// <summary>
/// Extends the client bootstrap configuration document with additional module-owned sections.
/// </summary>
public interface IApplicationConfigurationContributor
{
    /// <summary>
    /// Populates additional properties on <paramref name="context"/>.<see cref="ApplicationConfigurationContributorContext.Configuration"/>.
    /// </summary>
    Task ContributeAsync(ApplicationConfigurationContributorContext context);
}

/// <summary>
/// Context passed to <see cref="IApplicationConfigurationContributor.ContributeAsync"/>.
/// </summary>
/// <param name="Services">Scoped service provider for resolving contributor dependencies.</param>
/// <param name="Configuration">The bootstrap configuration document being assembled.</param>
public sealed record ApplicationConfigurationContributorContext(
    IServiceProvider Services,
    RamshaApplicationConfiguration Configuration);
