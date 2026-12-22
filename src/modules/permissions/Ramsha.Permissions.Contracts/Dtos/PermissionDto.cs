namespace Ramsha.Permissions.Contracts;

/// <summary>Metadata describing a registered permission definition and its supported providers.</summary>
public record PermissionDefinitionDto(string Name, string GroupName, string? Description, List<string> Providers)
{
    /// <summary>Gets or initializes the localized display name.</summary>
    public string? DisplayName { get; init; }

    /// <summary>Gets or initializes the localized display name of the owning group.</summary>
    public string? GroupDisplayName { get; init; }

    /// <summary>Gets or initializes the localized description of the owning group.</summary>
    public string? GroupDescription { get; init; }
}
