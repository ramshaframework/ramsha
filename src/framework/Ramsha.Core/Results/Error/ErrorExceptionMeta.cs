using System.Collections;
using System.Reflection;
using System.Text.Json.Serialization;

namespace Ramsha;

/// <summary>
/// Serializable snapshot of exception metadata attached to an <see cref="RamshaErrorContext"/>.
/// </summary>
public readonly partial record struct ErrorExceptionMeta([property: JsonIgnore] Exception Exception)
{
    /// <summary>Gets the exception message.</summary>
    public string Message { get; } = Exception.Message;

    /// <summary>Gets the exception HRESULT code.</summary>
    public int HResult { get; } = Exception.HResult;

    /// <summary>Gets the exception source name, if any.</summary>
    public string? Source { get; } = Exception.Source;

    /// <summary>Gets the captured stack trace string, if any.</summary>
    public string? StackTrace { get; } = Exception.StackTrace;

    /// <summary>Gets the method that threw the exception.</summary>
    [JsonIgnore]
    public MethodBase? TargetSite { get; } = Exception.TargetSite;

    /// <summary>Gets the exception data dictionary.</summary>
    [JsonIgnore]
    public IDictionary? Data { get; } = Exception.Data;

    /// <summary>Gets metadata snapshots for nested inner exceptions.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IEnumerable<ErrorExceptionMeta>? InnerExceptions { get; init; } = null;
}

partial record struct ErrorExceptionMeta
{
    /// <summary>Walks <see cref="Exception.InnerException"/> chain and yields metadata snapshots.</summary>
    public static IEnumerable<ErrorExceptionMeta> BuildInternalErrors(Exception exception)
    {
        while (exception.InnerException is not null)
        {
            exception = exception.InnerException;
            yield return new(exception);
        }
    }
}
