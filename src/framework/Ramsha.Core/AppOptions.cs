using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;

namespace Ramsha;

/// <summary>
/// Options supplied while bootstrapping a Ramsha application instance.
/// </summary>
public class AppCreationOptions
{
    /// <summary>Gets the service collection being configured.</summary>
    [NotNull]
    public IServiceCollection Services { get; }

    /// <summary>Gets configuration builder options for loading settings sources.</summary>
    [NotNull]
    public ConfigurationBuilderOptions Configuration { get; }

    /// <summary>Gets or sets the logical application name.</summary>
    public string? AppName { get; set; }

    /// <summary>Gets or sets the hosting environment name.</summary>
    public string? Environment { get; set; }

    /// <summary>Initializes a new instance of <see cref="AppCreationOptions"/>.</summary>
    public AppCreationOptions([NotNull] IServiceCollection services)
    {
        Services = services;
        Configuration = new ConfigurationBuilderOptions();
    }
}

/// <summary>
/// Settings controlling how JSON, secrets, environment variable, and CLI configuration sources are loaded.
/// </summary>
public class ConfigurationBuilderOptions
{
    /// <summary>Gets or sets the assembly used to discover user secrets.</summary>
    public Assembly? UserSecretsAssembly { get; set; }

    /// <summary>Gets or sets the explicit user secrets identifier.</summary>
    public string? UserSecretsId { get; set; }

    /// <summary>Gets or sets the base configuration file name without extension.</summary>
    public string FileName { get; set; } = "appsettings";

    /// <summary>Gets or sets whether the base configuration file is optional.</summary>
    public bool Optional { get; set; } = true;

    /// <summary>Gets or sets whether configuration reloads when underlying files change.</summary>
    public bool ReloadOnChange { get; set; } = true;

    /// <summary>Gets or sets the environment name used for environment-specific configuration files.</summary>
    public string? EnvironmentName { get; set; }

    /// <summary>Gets or sets the base directory used to resolve configuration files.</summary>
    public string? BasePath { get; set; }

    /// <summary>Gets or sets the optional prefix filter for environment variables.</summary>
    public string? EnvironmentVariablesPrefix { get; set; }

    /// <summary>Gets or sets optional command-line arguments to include in configuration.</summary>
    public string[]? CommandLineArgs { get; set; }
}
