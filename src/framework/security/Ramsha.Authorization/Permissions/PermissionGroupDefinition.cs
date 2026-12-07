using Ramsha.Localization.Abstractions;

namespace Ramsha.Authorization;

public class PermissionGroupDefinition
{
    public string Name { get; set; } = default!;
    public string? DisplayName { get; set; }
    public ILocalizableString? LocalizableDisplayName { get; set; }
    public string? Description { get; set; }
    public ILocalizableString? LocalizableDescription { get; set; }
    public List<PermissionDefinition> Permissions { get; set; } = [];
}


