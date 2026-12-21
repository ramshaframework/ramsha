namespace Ramsha;

/// <summary>
/// Marks a writable public property for automatic DI property injection.
/// </summary>
[Serializable]
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class InjectableAttribute : Attribute
{
    /// <summary>Gets or sets the optional DI service key used when resolving the property value.</summary>
    public object? ServiceKey { get; init; }

    /// <inheritdoc />
    public override bool Equals(object? obj) => Match(obj);

    /// <inheritdoc />
    public override bool Match(object? obj)
    {
        if (obj is InjectableAttribute attribute)
        {
            return object.Equals(ServiceKey, attribute.ServiceKey);
        }

        return false;
    }

    /// <inheritdoc />
    public override int GetHashCode() => ServiceKey?.GetHashCode() ?? 0;

    /// <inheritdoc />
    public override bool IsDefaultAttribute() => ServiceKey == null;
}
