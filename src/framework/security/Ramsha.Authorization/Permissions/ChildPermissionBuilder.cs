namespace Ramsha.Authorization;

/// <summary>
/// Builder for adding child permissions under a parent <see cref="PermissionDefinition"/>.
/// </summary>
public class ChildPermissionBuilder
{
    private readonly PermissionDefinition _parent;

    /// <summary>
    /// Initializes a new instance of <see cref="ChildPermissionBuilder"/>.
    /// </summary>
    /// <param name="parent">The parent permission definition.</param>
    public ChildPermissionBuilder(PermissionDefinition parent)
    {
        _parent = parent;
    }

    /// <summary>
    /// Fluent child definition; <see cref="Add"/> remains available with its original return type.
    /// </summary>
    /// <param name="name">The unique permission name.</param>
    /// <param name="description">An optional description.</param>
    public PermissionBuilder Permission(string name, string? description = null)
        => new(Add(name, description));

    /// <summary>
    /// Adds a child permission inheriting the parent's group name.
    /// </summary>
    /// <param name="name">The unique permission name.</param>
    /// <param name="description">An optional description.</param>
    public PermissionDefinition Add(string name, string? description = null)
    {
        var child = new PermissionDefinition
        {
            Name = name,
            GroupName = _parent.GroupName,
            Description = description
        };

        _parent.Children.Add(child);
        return child;
    }
}
