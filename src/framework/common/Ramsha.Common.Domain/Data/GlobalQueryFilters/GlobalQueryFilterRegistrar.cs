using Microsoft.Extensions.DependencyInjection;

namespace Ramsha.Common.Domain;

/// <summary>
/// Base registrar adding global query filter provider types declared in <see cref="DbContextRegistrationOptionsBase"/>.
/// </summary>
/// <typeparam name="TOptions">The DbContext registration options type.</typeparam>
public abstract class GlobalQueryFilterRegistrar<TOptions>
    where TOptions : DbContextRegistrationOptionsBase
{
    /// <summary>Gets the DbContext registration options.</summary>
    public TOptions Options { get; }

    /// <summary>
    /// Initializes a new instance of <see cref="GlobalQueryFilterRegistrar{TOptions}"/>.
    /// </summary>
    public GlobalQueryFilterRegistrar(TOptions options)
    {
        Options = options;
    }

    /// <summary>Registers all configured filter providers as singletons in DI.</summary>
    public void RegisterFilters()
    {
        foreach (var filterProvider in Options.GlobalQueryFilterProviders)
        {
            Options.Services.AddSingleton(filterProvider);
            Options.Services.AddSingleton(
                GetGlobalQueryProviderInterface(Options.OriginalDbContextType),
                filterProvider);
        }
    }

    /// <summary>Returns the provider interface type closed over <paramref name="dbContextType"/>.</summary>
    protected abstract Type GetGlobalQueryProviderInterface(Type dbContextType);
}
