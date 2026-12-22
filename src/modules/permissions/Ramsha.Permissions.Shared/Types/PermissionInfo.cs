namespace Ramsha.Permissions.Shared;

/// <summary>Summary state of a permission assignment for a provider target.</summary>
public record PermissionInfo(string Name, bool IsAssigned)
{
    /// <summary>Direct branch state only; null for non-branch providers.</summary>
    public PermissionOverrideState? OverrideState { get; init; }
}

/// <summary>Detailed permission assignment state including optional provider sources.</summary>
public record PermissionDetail(string Name, bool IsAssigned, List<PermissionProviderInfo>? Providers = null);
