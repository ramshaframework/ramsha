namespace Ramsha.Authorization;

public class ChildPermissionBuilder
{
    private readonly PermissionDefinition _parent;

    public ChildPermissionBuilder(PermissionDefinition parent)
    {
        _parent = parent;
    }

    /// <summary>Fluent child definition; Add remains available with its original return type.</summary>
    public PermissionBuilder Permission(string name, string? description = null)
        => new(Add(name, description));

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


