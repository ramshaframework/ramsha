using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Ramsha.AspNetCore.Mvc;
using Ramsha.EntityFrameworkCore;
using Ramsha.Localization;
using Ramsha.Translations;
using Ramsha.Translations.Api;
using Ramsha.Translations.Contracts;
using Ramsha.Translations.Domain;
using Ramsha.Translations.Persistence;

namespace Ramsha.Tests;

public sealed class TranslationsModuleIntegrationTests
{
    [Fact]
    public async Task Consumer_module_needs_only_dependency_and_context_registration()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddRamsha(r => r.AddModule<ConsumerTranslationsModule>());
        await using var app = builder.Build();
        using var scope = app.Services.CreateScope();
        var services = scope.ServiceProvider;
        Assert.True(services.GetRequiredService<IOptions<RamshaApplicationConfigurationOptions>>().Value.Enabled);
        var options = services.GetRequiredService<IOptions<RamshaLocalizationEndpointOptions>>().Value;
        Assert.True(options.Enabled);
        Assert.True(options.Resources.ContainsKey("Ramsha"));
        Assert.True(services.GetRequiredService<IOptions<RamshaLocalizationOptions>>().Value.Resources.Get("Ramsha").IsClient);
        Assert.All(options.Resources.Values, access => Assert.True(access.AllowAnonymous));
        Assert.True(options.ConfigAccess.AllowAnonymous);
        Assert.True(services.GetRequiredService<IOptions<RamshaApplicationConfigurationOptions>>().Value.Access.AllowAnonymous);
        Assert.IsType<TranslationsLanguagesProvider>(services.GetRequiredService<ILocalizationLanguagesProvider>());
        Assert.NotNull(services.GetRequiredService<TranslationsResourcesStore>());
        Assert.NotNull(services.GetRequiredService<ITranslationsService>());
        Assert.NotNull(services.GetRequiredService<ITranslationEditorService>());
        Assert.Equal(typeof(ConsumerTranslationsDbContext),
            services.GetRequiredService<IEfDbContextTypeProvider>().GetDbContextType(typeof(ITranslationsDbContext)));
        var controllers = services.GetRequiredService<IActionDescriptorCollectionProvider>()
            .ActionDescriptors.Items.OfType<ControllerActionDescriptor>().Select(a => a.ControllerTypeInfo.AsType()).ToArray();
        Assert.Contains(typeof(ApplicationConfigurationController), controllers);
        Assert.Contains(typeof(LocalizationController), controllers);
        Assert.Contains(typeof(ApplicationLocalizationController), controllers);
        Assert.NotNull(services.GetRequiredService<IApplicationLocalizationService>());
        Assert.NotNull(services.GetRequiredService<IApplicationConfigurationService>());
        Assert.Contains(typeof(TranslationsController), controllers);
        Assert.Contains(typeof(LanguagesController), controllers);
    }

    public class ConsumerTranslationsModule : RamshaModule
    {
        public override void Register(RegisterContext context) => context.DependsOn<TranslationsModule>();
        public override void BuildServices(BuildServicesContext context)
            => context.Services.AddRamshaDbContext<ConsumerTranslationsDbContext>(o => o.ReplaceDbContext<ITranslationsDbContext>());
    }

    public class ConsumerTranslationsDbContext(DbContextOptions<ConsumerTranslationsDbContext> options)
        : RamshaEFDbContext<ConsumerTranslationsDbContext>(options), ITranslationsDbContext
    {
        public DbSet<Translation> Translations { get; set; } = null!;
        public DbSet<Language> Languages { get; set; } = null!;
        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);
            builder.ConfigureTranslations();
        }
    }
}
