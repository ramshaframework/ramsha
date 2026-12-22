using Microsoft.AspNetCore.Identity;

namespace Ramsha.Identity.Domain;

/// <summary>
/// Options for configuring ASP.NET Core Identity defaults and <see cref="IdentityBuilder"/> callbacks during startup.
/// </summary>
public class RamshaIdentityOptions
{
    /// <summary>Gets or sets the optional delegate configuring bootstrap <see cref="IdentityOptions"/>.</summary>
    public Action<IdentityOptions>? IdentityOptionsAction { get; set; }

    internal List<Action<IdentityBuilder>> ConfigureIdentityActions { get; } = [];

    /// <summary>Registers a callback invoked against the <see cref="IdentityBuilder"/> during service build.</summary>
    public RamshaIdentityOptions ConfigureIdentity(Action<IdentityBuilder> action)
    {
        ConfigureIdentityActions.Add(action);
        return this;
    }
}
