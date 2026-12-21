using Microsoft.Extensions.Hosting;

namespace Ramsha;

/// <summary>
/// Convenience environment check extensions for <see cref="IRamshaHostEnvironment"/>.
/// </summary>
public static class HostEnvironmentExtensions
{
    /// <summary>Returns <see langword="true"/> if the current environment is Development.</summary>
    public static bool IsDevelopment(this IRamshaHostEnvironment hostEnvironment)
    {
        return hostEnvironment.IsEnvironment(Environments.Development);
    }

    /// <summary>Returns <see langword="true"/> if the current environment is Staging.</summary>
    public static bool IsStaging(this IRamshaHostEnvironment hostEnvironment)
    {
        return hostEnvironment.IsEnvironment(Environments.Staging);
    }

    /// <summary>Returns <see langword="true"/> if the current environment is Production.</summary>
    public static bool IsProduction(this IRamshaHostEnvironment hostEnvironment)
    {
        return hostEnvironment.IsEnvironment(Environments.Production);
    }

    /// <summary>Performs a case-insensitive check against <paramref name="environmentName"/>.</summary>
    public static bool IsEnvironment(this IRamshaHostEnvironment hostEnvironment, string environmentName)
    {
        return string.Equals(
            hostEnvironment.EnvironmentName,
            environmentName,
            StringComparison.OrdinalIgnoreCase);
    }
}
