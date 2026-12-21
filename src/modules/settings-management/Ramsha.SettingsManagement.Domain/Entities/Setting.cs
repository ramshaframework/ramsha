using Ramsha.Common.Domain;

namespace Ramsha.SettingsManagement.Domain;

/// <summary>
/// Entity persisting a scoped setting value override.
/// </summary>
public class Setting : Entity<Guid>
{
    /// <summary>Gets or sets the optimistic concurrency token updated on each write.</summary>
    public string ConcurrencyStamp { get; set; } = Guid.NewGuid().ToString("N");

    /// <summary>Gets or sets the setting definition name.</summary>
    public string Name { get; set; }

    /// <summary>Gets or sets the serialized (or protected) setting value.</summary>
    public string? Value { get; set; }

    /// <summary>Gets or sets the owning provider scope name.</summary>
    public string ProviderName { get; set; }

    /// <summary>Gets or sets the optional provider scope key.</summary>
    public string? ProviderKey { get; set; }
}
