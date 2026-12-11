namespace Ramsha.Permissions.Contracts;

/// <summary>Explicit workspace activation. No automatic accounts, grants or migrations.</summary>
public sealed class PermissionWorkspaceOptions
{
    public bool Enabled { get; set; }
}
