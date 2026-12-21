using System.Reflection;
using Microsoft.AspNetCore.Mvc.ApplicationParts;

namespace Ramsha.AspNetCore.Mvc;

/// <summary>
/// MVC <see cref="ApplicationPart"/> exposing a single dynamically supplied type.
/// </summary>
public class GenericApplicationPart : ApplicationPart, IApplicationPartTypeProvider
{
    /// <summary>
    /// Initializes a new instance of <see cref="GenericApplicationPart"/> for <paramref name="type"/>.
    /// </summary>
    public GenericApplicationPart(Type type)
    {
        Types = [type.GetTypeInfo()];
    }

    /// <inheritdoc />
    public override string Name => "GenericApplicationPart";

    /// <inheritdoc />
    public IEnumerable<TypeInfo> Types { get; }
}
