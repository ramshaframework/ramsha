using System.Reflection;

namespace Ramsha;

/// <summary>
/// Reflection utilities for inspecting generic type inheritance hierarchies.
/// </summary>
public static class ReflectionHelper
{
    /// <summary>Returns <see langword="true"/> if <paramref name="givenType"/> implements or inherits from the open generic type <paramref name="genericType"/>.</summary>
    public static bool IsAssignableToGenericType(Type givenType, Type genericType)
    {
        var givenTypeInfo = givenType.GetTypeInfo();

        if (givenTypeInfo.IsGenericType && givenType.GetGenericTypeDefinition() == genericType)
        {
            return true;
        }

        foreach (var interfaceType in givenTypeInfo.GetInterfaces())
        {
            if (interfaceType.GetTypeInfo().IsGenericType && interfaceType.GetGenericTypeDefinition() == genericType)
            {
                return true;
            }
        }

        if (givenTypeInfo.BaseType == null)
        {
            return false;
        }

        return IsAssignableToGenericType(givenTypeInfo.BaseType, genericType);
    }
}
