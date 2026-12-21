namespace Ramsha.Common.Domain;

/// <summary>
/// Stores named database connection strings and optional aliases.
/// </summary>
public class ConnectionStringsOptions
{
    private readonly Dictionary<string, string> _lookup = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets the configured connection strings keyed case-insensitively by name.</summary>
    public Dictionary<string, string> ConnectionStrings { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets the default connection string, if configured.</summary>
    public string? Default { get; private set; }

    internal void Initialize()
    {
        _lookup.Clear();
        foreach (var kvp in ConnectionStrings)
        {
            _lookup[kvp.Key] = kvp.Value;
        }

        Default = ConnectionStrings.ContainsKey("Default") ? ConnectionStrings["Default"] : null;
    }

    /// <summary>Registers alias mappings pointing additional names to existing connection strings.</summary>
    public void ConfigureAliases(Action<AliasMappingBuilder> configureAction)
    {
        var builder = new AliasMappingBuilder(_lookup, ConnectionStrings);
        configureAction(builder);
    }

    /// <summary>Gets the connection string matching <paramref name="nameOrAlias"/>, or <see cref="Default"/>.</summary>
    public string Get(string nameOrAlias)
    {
        return _lookup.TryGetValue(nameOrAlias, out var conn) ? conn : Default!;
    }

    /// <summary>Adds or updates a named connection string, setting <see cref="Default"/> if unset.</summary>
    public void SetConnectionString(string name, string connectionString)
    {
        ConnectionStrings[name] = connectionString;
        _lookup[name] = connectionString;
        if (Default == null)
        {
            Default = connectionString;
        }
    }
}

/// <summary>
/// Fluent builder for mapping alias names onto configured connection strings.
/// </summary>
public class AliasMappingBuilder
{
    private readonly Dictionary<string, string> _lookup;
    private readonly Dictionary<string, string> _connections;

    internal AliasMappingBuilder(Dictionary<string, string> lookup, Dictionary<string, string> connections)
    {
        _lookup = lookup;
        _connections = connections;
    }

    /// <summary>Maps a single <paramref name="alias"/> to <paramref name="connectionName"/>.</summary>
    public void Map(string connectionName, string alias)
    {
        if (!_connections.ContainsKey(connectionName))
        {
            throw new KeyNotFoundException($"Connection '{connectionName}' not found.");
        }

        _lookup[alias] = _connections[connectionName];
    }

    /// <summary>Maps multiple <paramref name="aliases"/> to <paramref name="connectionName"/>.</summary>
    public void Map(string connectionName, string[] aliases)
    {
        _lookup[connectionName] = _connections[connectionName];
        foreach (var alias in aliases)
        {
            Map(connectionName, alias);
        }
    }
}
