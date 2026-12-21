namespace Ramsha.Common.Domain;

/// <summary>
/// Resolves database connection strings by logical name.
/// </summary>
public interface IConnectionStringResolver
{
    /// <summary>Asynchronously resolves the named connection string (or the default when omitted).</summary>
    Task<string?> ResolveAsync(string? connectionStringName = null);

    /// <summary>Synchronously resolves the named connection string (or the default when omitted).</summary>
    string? Resolve(string? connectionStringName = null);
}
