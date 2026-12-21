using System.Data.Common;

namespace Ramsha.EntityFrameworkCore;

/// <summary>
/// Ambient creation context carrying connection metadata while instantiating an EF Core DbContext.
/// </summary>
public class DbContextCreationContext
{
    private static readonly AsyncLocal<DbContextCreationContext> _current = new();

    /// <summary>
    /// Gets the current ambient <see cref="DbContextCreationContext"/>.
    /// </summary>
    public static DbContextCreationContext Current => _current.Value!;

    /// <summary>
    /// Gets the logical connection string name.
    /// </summary>
    public string ConnectionStringName { get; }

    /// <summary>
    /// Gets the resolved database connection string.
    /// </summary>
    public string ConnectionString { get; }

    /// <summary>
    /// Gets the optional existing <see cref="DbConnection"/> to reuse across contexts in the same transaction.
    /// </summary>
    public DbConnection? ExistingConnection { get; internal set; }

    /// <summary>
    /// Initializes a new instance of <see cref="DbContextCreationContext"/>.
    /// </summary>
    /// <param name="connectionStringName">The logical connection string name.</param>
    /// <param name="connectionString">The resolved connection string.</param>
    public DbContextCreationContext(string connectionStringName, string connectionString)
    {
        ConnectionStringName = connectionStringName;
        ConnectionString = connectionString;
    }

    /// <summary>
    /// Activates <paramref name="context"/> as the ambient creation context until the returned scope is disposed.
    /// </summary>
    /// <param name="context">The context to push onto the async-local stack.</param>
    public static IDisposable Use(DbContextCreationContext context)
    {
        var previousValue = Current;
        _current.Value = context;
        return new OnDispose(() => _current.Value = previousValue);
    }
}
