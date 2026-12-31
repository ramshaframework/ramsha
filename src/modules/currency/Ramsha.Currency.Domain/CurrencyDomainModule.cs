namespace Ramsha.Currency.Domain;

/// <summary>
/// Domain module registering currency core services, definitions, rate resolution,
/// and the initialization hook that seeds currency and provider definitions.
/// </summary>
public class CurrencyDomainModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context)
        => context.DependsOn<CurrencySharedModule>()
            .DependsOn<CommonDomainModule>();

    /// <inheritdoc />
    public override void BuildServices(BuildServicesContext context)
    {
        context.Services.AddCurrencyCoreServices();
        context.Services.AddCurrencyDomainService();

        context.Configure<RamshaHooksOptions>(options =>
        {
            options.InitHookContributors.Add<CurrencyDomainInitHookContributor>();
        });
    }
}
