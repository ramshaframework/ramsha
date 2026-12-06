using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Ramsha.SettingsManagement.Contracts;

public record SettingValueDto(string Name, object? Value)
{
    public string? GroupName { get; init; }
    /// <summary>True only for a value in the requested provider scope, not the definition default.</summary>
    public bool HasOverride { get; init; }
    public bool IsSecret { get; init; }
}

