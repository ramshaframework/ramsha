using Ramsha.Permissions.Shared;

namespace Ramsha.Permissions.Contracts;

public sealed record PermissionProviderDto(string Name, int PermissionCount)
{
    public bool IsManagementEnabled { get; init; } = true;
}

/// <summary>Direct state and optional company baseline for ONE provider/key; not all sources of a target user's effective access.</summary>
public sealed record PermissionEditorDto(string ProviderName, string ProviderKey,
    IReadOnlyList<PermissionEditorGroupDto> Groups)
{
    public PermissionPolicySnapshot? Policy { get; init; }
}

public sealed record PermissionEditorGroupDto(string Name, string? DisplayName, string? Description,
    IReadOnlyList<PermissionEditorItemDto> Permissions);

/// <summary>IsGranted is a direct stored grant. IsAllowed controls enabling for this provider.
/// A disallowed but still granted legacy assignment can be removed. Children imply no grant inheritance.</summary>
public sealed record PermissionEditorItemDto(string Name, string? DisplayName, string? Description,
    bool IsGranted, bool IsAllowed, IReadOnlyList<PermissionEditorItemDto> Children)
{
    /// <summary>Direct local state; null for non-branch targets.</summary>
    public PermissionOverrideState? OverrideState { get; init; }
    /// <summary>Eligible company baseline before applying the local override.</summary>
    public bool IsInheritedGranted { get; init; }
    /// <summary>Result of this target's chain, NOT all sources of a user's access.</summary>
    public bool IsEffectiveGranted { get; init; }
}
