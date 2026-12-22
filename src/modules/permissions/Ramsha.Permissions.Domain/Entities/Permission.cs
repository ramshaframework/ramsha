using Ramsha.Common.Domain;

namespace Ramsha.Permissions.Domain;

/// <summary>
/// Persisted permission grant or branch-level denial record.
/// </summary>
public sealed class Permission : Entity<Guid>
{
    /// <summary>False preserves all legacy positive rows. True is valid only for RCB/UCB.</summary>
    public bool IsDenied { get; set; }

    /// <summary>Gets or sets the permission name.</summary>
    public string Name { get; set; }

    /// <summary>Gets or sets the permission provider code.</summary>
    public string ProviderName { get; set; }

    /// <summary>Gets or sets the canonical target provider key.</summary>
    public string? ProviderKey { get; set; }
}
