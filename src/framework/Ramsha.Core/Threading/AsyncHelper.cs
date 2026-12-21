using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Nito.AsyncEx;

namespace Ramsha;

/// <summary>
/// Helpers for inspecting asynchronous signatures and executing async delegates synchronously.
/// </summary>
public static class AsyncHelper
{
    /// <summary>Returns <see langword="true"/> if <paramref name="method"/> returns <see cref="Task"/> or <see cref="Task{TResult}"/>.</summary>
    public static bool IsAsync([NotNull] this MethodInfo method)
    {
        return method.ReturnType.IsTaskOrTaskOfT();
    }

    /// <summary>Returns <see langword="true"/> if <paramref name="type"/> is <see cref="Task"/> or <see cref="Task{TResult}"/>.</summary>
    public static bool IsTaskOrTaskOfT([NotNull] this Type type)
    {
        return type == typeof(Task) || (type.GetTypeInfo().IsGenericType && type.GetGenericTypeDefinition() == typeof(Task<>));
    }

    /// <summary>Returns <see langword="true"/> if <paramref name="type"/> is a generic <see cref="Task{TResult}"/>.</summary>
    public static bool IsTaskOfT([NotNull] this Type type)
    {
        return type.GetTypeInfo().IsGenericType && type.GetGenericTypeDefinition() == typeof(Task<>);
    }

    /// <summary>Unwraps <see cref="Task"/> to <c>void</c> and <see cref="Task{TResult}"/> to <c>TResult</c>.</summary>
    public static Type UnwrapTask([NotNull] Type type)
    {
        if (type == typeof(Task))
        {
            return typeof(void);
        }

        if (type.IsTaskOfT())
        {
            return type.GenericTypeArguments[0];
        }

        return type;
    }

    /// <summary>Executes an async function synchronously via <see cref="AsyncContext"/>.</summary>
    public static TResult RunSync<TResult>(Func<Task<TResult>> func)
    {
        return AsyncContext.Run(func);
    }

    /// <summary>Executes an async action synchronously via <see cref="AsyncContext"/>.</summary>
    public static void RunSync(Func<Task> action)
    {
        AsyncContext.Run(action);
    }
}
