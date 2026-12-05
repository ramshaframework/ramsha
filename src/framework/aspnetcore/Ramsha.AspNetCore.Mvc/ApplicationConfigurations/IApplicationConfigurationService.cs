namespace Ramsha.AspNetCore.Mvc;

public interface IApplicationConfigurationService
{
    Task<RamshaResult<RamshaApplicationConfiguration>> GetAsync(string? culture = null, bool includeLocalizationResources = false);
}

public interface IApplicationConfigurationContributor
{
    Task ContributeAsync(ApplicationConfigurationContributorContext context);
}

public sealed record ApplicationConfigurationContributorContext(
    IServiceProvider Services, RamshaApplicationConfiguration Configuration);
