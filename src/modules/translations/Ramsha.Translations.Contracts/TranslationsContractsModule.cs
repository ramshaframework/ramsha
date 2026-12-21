using Microsoft.Extensions.DependencyInjection;
using Ramsha.Authorization;
using Ramsha.Common.Contracts;
using Ramsha.Translations.Shared;

namespace Ramsha.Translations.Contracts;

/// <summary>
/// Contracts module registering translation DTOs, service interfaces, and permission definitions.
/// </summary>
public class TranslationsContractsModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context
            .DependsOn<TranslationsSharedModule>()
            .DependsOn<AuthorizationModule>()
            .DependsOn<CommonContractsModule>();
    }

    /// <inheritdoc />
    public override void BuildServices(BuildServicesContext context)
    {
        context.Services.AddTransient<TranslationsPermissionDefinitionProvider>();
        context.Services.Configure<RamshaPermissionOptions>(o => o.DefinitionProviders.TryAdd<TranslationsPermissionDefinitionProvider>());
    }
}
