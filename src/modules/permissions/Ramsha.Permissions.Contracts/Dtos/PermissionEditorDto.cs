namespace Ramsha.Permissions.Contracts;

public sealed record PermissionProviderDto(string Name, int PermissionCount);

/// <summary>Direct assignments for ONE provider/key; not the target user's effective access.</summary>
public sealed record PermissionEditorDto(string ProviderName, string ProviderKey,
    IReadOnlyList<PermissionEditorGroupDto> Groups);

public sealed record PermissionEditorGroupDto(string Name, string? DisplayName, string? Description,
    IReadOnlyList<PermissionEditorItemDto> Permissions);

/// <summary>IsGranted is a direct stored grant. IsAllowed controls enabling for this provider.
/// A disallowed but still granted legacy assignment can be removed. Children imply no grant inheritance.</summary>
public sealed record PermissionEditorItemDto(string Name, string? DisplayName, string? Description,
    bool IsGranted, bool IsAllowed, IReadOnlyList<PermissionEditorItemDto> Children);
