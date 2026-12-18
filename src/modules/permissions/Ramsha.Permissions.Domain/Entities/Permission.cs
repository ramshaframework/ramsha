using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Ramsha.Common.Domain;

namespace Ramsha.Permissions.Domain;

public sealed class Permission : Entity<Guid>
{
    /// <summary>False preserves all legacy positive rows. True is valid only for RCB/UCB.</summary>
    public bool IsDenied { get; set; }
    public string Name { get; set; }
    public string ProviderName { get; set; }
    public string? ProviderKey { get; set; }
}
