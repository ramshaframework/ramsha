using Microsoft.EntityFrameworkCore;

namespace Ramsha.EntityFrameworkCore;

/// <summary>
/// Central configuration store for EF Core DbContext pre-configuration, provider setup,
/// conventions, model creation hooks, and DbContext replacements.
/// </summary>
public class RamshaDbContextOptions
{
    internal Dictionary<Type, List<object>> OnConfiguringActions { get; }
    internal List<Action<RamshaDbContextConfigurationContext>> DefaultPreConfigureActions { get; }
    internal Action<RamshaDbContextConfigurationContext>? DefaultConfigureAction { get; set; }
    internal Dictionary<Type, List<object>> PreConfigureActions { get; }
    internal Dictionary<Type, object> ConfigureActions { get; }
    internal Dictionary<Type, Type> DbContextReplacements { get; }
    internal Action<DbContext, DbContextOptionsBuilder>? DefaultOnConfiguringAction { get; set; }
    internal Action<DbContext, ModelConfigurationBuilder>? DefaultConventionAction { get; set; }
    internal Dictionary<Type, List<object>> ConventionActions { get; }
    internal Action<DbContext, ModelBuilder>? DefaultOnModelCreatingAction { get; set; }
    internal Dictionary<Type, List<object>> OnModelCreatingActions { get; }

    /// <summary>
    /// Initializes a new instance of <see cref="RamshaDbContextOptions"/>.
    /// </summary>
    public RamshaDbContextOptions()
    {
        OnConfiguringActions = [];
        DefaultPreConfigureActions = [];
        PreConfigureActions = [];
        ConfigureActions = [];
        DbContextReplacements = [];
        ConventionActions = [];
        OnModelCreatingActions = [];
    }

    /// <summary>Registers a default pre-configuration callback executed for all DbContexts.</summary>
    public void PreConfigure(Action<RamshaDbContextConfigurationContext> action)
    {
        DefaultPreConfigureActions.Add(action);
    }

    /// <summary>Sets the default provider configuration callback for all DbContexts without a specific override.</summary>
    public void Configure(Action<RamshaDbContextConfigurationContext> action)
    {
        DefaultConfigureAction = action;
    }

    /// <summary>Sets the default EF Core model conventions callback executed for all DbContexts.</summary>
    public void ConfigureDefaultConvention(Action<DbContext, ModelConfigurationBuilder> action)
    {
        DefaultConventionAction = action;
    }

    /// <summary>Adds a model conventions callback scoped to <typeparamref name="TDbContext"/>.</summary>
    public void ConfigureConventions<TDbContext>(Action<TDbContext, ModelConfigurationBuilder> action)
        where TDbContext : RamshaEFDbContext<TDbContext>
    {
        var actions = ConventionActions.FirstOrDefault(x => x.Key == typeof(TDbContext)).Value;
        if (actions == null)
        {
            ConventionActions[typeof(TDbContext)] = new List<object>
            {
                new Action<DbContext, ModelConfigurationBuilder>((dbContext, builder) => action((TDbContext)dbContext, builder))
            };
            return;
        }

        actions.Add(action);
    }

    /// <summary>Adds an <c>OnConfiguring</c> callback scoped to <typeparamref name="TDbContext"/>.</summary>
    public void ConfigureOnConfiguring<TDbContext>(Action<TDbContext, DbContextOptionsBuilder> action)
        where TDbContext : RamshaEFDbContext<TDbContext>
    {
        var actions = OnConfiguringActions.FirstOrDefault(x => x.Key == typeof(TDbContext)).Value;
        if (actions == null)
        {
            OnConfiguringActions[typeof(TDbContext)] = new List<object>
            {
                new Action<DbContext, DbContextOptionsBuilder>((dbContext, builder) => action((TDbContext)dbContext, builder))
            };
            return;
        }

        actions.Add(action);
    }

    /// <summary>Sets the default <c>OnModelCreating</c> callback executed for all DbContexts.</summary>
    public void ConfigureDefaultOnModelCreating(Action<DbContext, ModelBuilder> action)
    {
        DefaultOnModelCreatingAction = action;
    }

    /// <summary>Sets the default <c>OnConfiguring</c> callback executed for all DbContexts.</summary>
    public void ConfigureDefaultOnConfiguring(Action<DbContext, DbContextOptionsBuilder> action)
    {
        DefaultOnConfiguringAction = action;
    }

    /// <summary>Adds an <c>OnModelCreating</c> callback scoped to <typeparamref name="TDbContext"/>.</summary>
    public void ConfigureOnModelCreating<TDbContext>(Action<TDbContext, ModelBuilder> action)
        where TDbContext : RamshaEFDbContext<TDbContext>
    {
        var actions = OnModelCreatingActions.FirstOrDefault(x => x.Key == typeof(TDbContext)).Value;
        if (actions == null)
        {
            OnModelCreatingActions[typeof(TDbContext)] = new List<object>
            {
                new Action<DbContext, ModelBuilder>((dbContext, builder) => action((TDbContext)dbContext, builder))
            };
            return;
        }

        actions.Add(action);
    }

    /// <summary>Returns <see langword="true"/> if a default configuration action has been registered.</summary>
    public bool IsConfiguredDefault()
    {
        return DefaultConfigureAction != null;
    }

    /// <summary>Adds a pre-configuration callback scoped to <typeparamref name="TDbContext"/>.</summary>
    public void PreConfigure<TDbContext>(Action<RamshaDbContextConfigurationContext<TDbContext>> action)
        where TDbContext : RamshaEFDbContext<TDbContext>
    {
        var actions = PreConfigureActions.FirstOrDefault(x => x.Key == typeof(TDbContext)).Value;
        if (actions == null)
        {
            PreConfigureActions[typeof(TDbContext)] = actions = new List<object>();
        }

        actions.Add(action);
    }

    /// <summary>Sets the provider configuration callback for <typeparamref name="TDbContext"/>.</summary>
    public void Configure<TDbContext>(Action<RamshaDbContextConfigurationContext<TDbContext>> action)
        where TDbContext : RamshaEFDbContext<TDbContext>
    {
        ConfigureActions[typeof(TDbContext)] = action;
    }

    /// <summary>Returns <see langword="true"/> if a configuration action is registered for <typeparamref name="TDbContext"/>.</summary>
    public bool IsConfigured<TDbContext>()
    {
        return IsConfigured(typeof(TDbContext));
    }

    /// <summary>Returns <see langword="true"/> if a configuration action is registered for <paramref name="dbContextType"/>.</summary>
    public bool IsConfigured(Type dbContextType)
    {
        return ConfigureActions.ContainsKey(dbContextType);
    }

    internal Type GetReplacedTypeOrSelf(Type dbContextType)
    {
        var replacementType = dbContextType;
        while (true)
        {
            var foundType = DbContextReplacements.LastOrDefault(x => x.Key == replacementType);
            if (!foundType.Equals(default(KeyValuePair<Type, Type>)))
            {
                if (foundType.Value == dbContextType)
                {
                    throw new Exception(
                        "Circular DbContext replacement found for " +
                        dbContextType.AssemblyQualifiedName);
                }

                replacementType = foundType.Value;
            }
            else
            {
                return replacementType;
            }
        }
    }
}
