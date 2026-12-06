using Ramsha.Localization.Abstractions;

namespace Ramsha.Authorization;

public class PermissionDefinition
{
    public string Name { get; set; } = default!;
    public string? DisplayName { get; set; }
    public ILocalizableString? LocalizableDisplayName { get; set; }
    public string GroupName { get; set; } = default!;
    public string? Description { get; set; }
    public ILocalizableString? LocalizableDescription { get; set; }
    public List<PermissionDefinition> Children { get; set; } = [];
    public List<string> Providers { get; set; } = [];
}


