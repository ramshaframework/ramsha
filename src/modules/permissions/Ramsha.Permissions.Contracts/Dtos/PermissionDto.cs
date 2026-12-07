

namespace Ramsha.Permissions.Contracts;

public record PermissionDefinitionDto(string Name, string GroupName, string? Description, List<string> Providers)
{
    public string? DisplayName { get; init; }
    public string? GroupDisplayName { get; init; }
    public string? GroupDescription { get; init; }
}



