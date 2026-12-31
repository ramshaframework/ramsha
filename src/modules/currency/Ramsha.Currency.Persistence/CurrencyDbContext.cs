using Microsoft.EntityFrameworkCore;
using Ramsha.Common.Domain;
using Ramsha.Currency.Domain;
using Ramsha.EntityFrameworkCore;

namespace Ramsha.Currency.Persistence;

/// <summary>
/// EF Core database context contract for currencies, functional currency settings,
/// exchange rate providers, exchange rates, and fetch logs.
/// </summary>
[ConnectionString(CurrencyDbContextProperties.ConnectionStringName)]
public interface ICurrencyDbContext : IRamshaEFDbContext
{
    /// <summary>Gets the currencies set.</summary>
    DbSet<Currency> Currencies { get; }

    /// <summary>Gets the exchange rates set.</summary>
    DbSet<ExchangeRate> ExchangeRates { get; }

    /// <summary>Gets the functional (base) currency settings set.</summary>
    DbSet<BaseCurrencySetting> BaseCurrencySettings { get; }

    /// <summary>Gets the exchange rate providers set.</summary>
    DbSet<ExchangeRateProvider> ExchangeRateProviders { get; }

    /// <summary>Gets the rate fetch logs set.</summary>
    DbSet<RateFetchLog> RateFetchLogs { get; }
}

/// <summary>
/// Default EF Core database context persisting currency domain entities.
/// </summary>
[ConnectionString(CurrencyDbContextProperties.ConnectionStringName)]
public class CurrencyDbContext(DbContextOptions<CurrencyDbContext> options)
    : RamshaEFDbContext<CurrencyDbContext>(options), ICurrencyDbContext
{
    /// <inheritdoc />
    public DbSet<Currency> Currencies => Set<Currency>();

    /// <inheritdoc />
    public DbSet<ExchangeRate> ExchangeRates => Set<ExchangeRate>();

    /// <inheritdoc />
    public DbSet<BaseCurrencySetting> BaseCurrencySettings => Set<BaseCurrencySetting>();

    /// <inheritdoc />
    public DbSet<ExchangeRateProvider> ExchangeRateProviders => Set<ExchangeRateProvider>();

    /// <inheritdoc />
    public DbSet<RateFetchLog> RateFetchLogs => Set<RateFetchLog>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ConfigureCurrency();
        base.OnModelCreating(modelBuilder);
    }
}
