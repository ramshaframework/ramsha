using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Ramsha.Jwt.Domain;
using Ramsha.Jwt.Persistence;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.Tests;

public sealed class PostgreSqlFactAttribute : FactAttribute
{
    public PostgreSqlFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("RAMSHA_TEST_POSTGRES")))
        {
            Skip = "Set RAMSHA_TEST_POSTGRES to run PostgreSQL integration tests.";
        }
    }
}

public sealed class PostgreSqlRefreshTokenTests
{
    [PostgreSqlFact]
    public async Task PostgreSql_stale_concurrent_rotation_consumes_the_token_once()
    {
        await using var fixture = await Fixture.CreateAsync();
        using (var scope = fixture.App.Services.CreateScope())
        {
            var manager = scope.ServiceProvider.GetRequiredService<RefreshTokenManager>();
            await manager.CreateAsync("user-1", "old", DateTime.UtcNow.AddHours(1));
        }

        RamshaRefreshToken stale1;
        RamshaRefreshToken stale2;
        using (var scope = fixture.App.Services.CreateScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<IRefreshTokenRepository>();
            stale1 = (await repository.FindAsync(x => x.Token == "old"))!;
            stale2 = (await repository.ReadOnlyAsync(x => x.Token == "old"))!;
            Assert.NotSame(stale1, stale2);
        }

        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<bool> RotateAsync(RamshaRefreshToken current, string replacement)
        {
            using var scope = fixture.App.Services.CreateScope();
            var manager = scope.ServiceProvider.GetRequiredService<RefreshTokenManager>();
            await start.Task;
            return await manager.RotateAsync(current, replacement, DateTime.UtcNow.AddHours(1)) is not null;
        }

        var first = RotateAsync(stale1, "winner");
        var second = RotateAsync(stale2, "loser");
        start.SetResult();
        var outcomes = await Task.WhenAll(first, second);
        Assert.Single(outcomes.Where(success => success));

        using (var scope = fixture.App.Services.CreateScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<IRefreshTokenRepository>();
            Assert.True((await repository.FindByTokenAsync("old"))!.IsRevoked);
            var active = Assert.Single(await repository.GetAllActiveForUser("user-1"));
            Assert.Contains(active.Token, new[] { RefreshTokenHash.Hash("winner"), RefreshTokenHash.Hash("loser") });
            Assert.Equal(1, (await repository.FindByTokenAsync("winner") is null ? 0 : 1) +
                (await repository.FindByTokenAsync("loser") is null ? 0 : 1));
        }
    }

    [PostgreSqlFact]
    public async Task PostgreSql_model_creates_unique_storage_and_cleanup_indexes()
    {
        await using var fixture = await Fixture.CreateAsync();
        using var scope = fixture.App.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<JwtDbContext>();
        var indexes = await db.Database.SqlQueryRaw<string>(
            "SELECT indexname::text AS \"Value\" FROM pg_indexes WHERE schemaname = current_schema() AND tablename = 'RamshaRefreshTokens'").ToListAsync();
        Assert.Contains("IX_RamshaRefreshTokens_Token", indexes);
        Assert.Contains("IX_RamshaRefreshTokens_ExpiresOn", indexes);
        Assert.Contains("IX_RamshaRefreshTokens_RevokedOn", indexes);
        var unique = await db.Database.SqlQueryRaw<bool>(
            "SELECT i.indisunique AS \"Value\" FROM pg_index i JOIN pg_class c ON c.oid = i.indexrelid JOIN pg_namespace n ON n.oid = c.relnamespace WHERE n.nspname = current_schema() AND c.relname = 'IX_RamshaRefreshTokens_Token'").SingleAsync();
        Assert.True(unique);
    }

    [PostgreSqlFact]
    public async Task PostgreSql_replacement_failure_rolls_back_revocation_and_preserves_hashes()
    {
        await using var fixture = await Fixture.CreateAsync();
        using (var scope = fixture.App.Services.CreateScope())
        {
            var work = scope.ServiceProvider.GetRequiredService<IUnitOfWorkManager>();
            using var unit = work.Begin(new() { IsTransactional = true });
            var manager = scope.ServiceProvider.GetRequiredService<RefreshTokenManager>();
            await manager.CreateAsync("user-1", "old", DateTime.UtcNow.AddHours(1));
            await manager.CreateAsync("user-2", "duplicate", DateTime.UtcNow.AddHours(1));
            await unit.CompleteAsync();
        }

        using (var scope = fixture.App.Services.CreateScope())
        {
            var work = scope.ServiceProvider.GetRequiredService<IUnitOfWorkManager>();
            using var unit = work.Begin(new() { IsTransactional = true });
            var repository = scope.ServiceProvider.GetRequiredService<IRefreshTokenRepository>();
            var manager = scope.ServiceProvider.GetRequiredService<RefreshTokenManager>();
            var old = (await repository.FindByTokenAsync("old"))!;
            await Assert.ThrowsAsync<DbUpdateException>(() => manager.RotateAsync(old, "duplicate", DateTime.UtcNow.AddHours(1)));
            Assert.True(unit.IsRolledBack);
            Assert.True(old.IsActive);
        }

        using (var scope = fixture.App.Services.CreateScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<IRefreshTokenRepository>();
            Assert.True((await repository.FindByTokenAsync("old"))!.IsActive);
            Assert.Equal(RefreshTokenHash.Hash("old"), Assert.Single(await repository.GetAllActiveForUser("user-1")).Token);
            Assert.Equal(RefreshTokenHash.Hash("duplicate"), Assert.Single(await repository.GetAllActiveForUser("user-2")).Token);
        }
    }

    private sealed class Fixture(WebApplication app, string adminConnection, string schema) : IAsyncDisposable
    {
        public WebApplication App => app;

        public static async Task<Fixture> CreateAsync()
        {
            var admin = Environment.GetEnvironmentVariable("RAMSHA_TEST_POSTGRES")!;
            var schema = "ramsha_jwt_" + Guid.NewGuid().ToString("N");
            await using (var connection = new NpgsqlConnection(admin))
            {
                await connection.OpenAsync();
                await using var command = new NpgsqlCommand($"CREATE SCHEMA \"{schema}\"", connection);
                await command.ExecuteNonQueryAsync();
            }

            WebApplication? app = null;
            try
            {
                var builder = new NpgsqlConnectionStringBuilder(admin) { SearchPath = schema, Pooling = false };
                var host = WebApplication.CreateBuilder();
                host.Configuration[$"ConnectionStrings:{JwtDbContextConstants.ConnectionStringName}"] = builder.ConnectionString;
                host.Services.AddRamsha(r => r.AddModule<JwtPersistenceModule>());
                host.Services.AddScoped(_ => new DbContextOptionsBuilder<JwtDbContext>().UseNpgsql(builder.ConnectionString).Options);
                app = host.Build();
                using (var scope = app.Services.CreateScope())
                {
                    await scope.ServiceProvider.GetRequiredService<JwtDbContext>().Database.EnsureCreatedAsync();
                }
                return new(app, admin, schema);
            }
            catch
            {
                if (app is not null) await app.DisposeAsync();
                await DropSchemaAsync(admin, schema);
                throw;
            }
        }

        public async ValueTask DisposeAsync()
        {
            try
            {
                await app.DisposeAsync();
            }
            finally
            {
                await DropSchemaAsync(adminConnection, schema);
            }
        }

        private static async Task DropSchemaAsync(string connectionString, string schema)
        {
            await using var connection = new NpgsqlConnection(connectionString);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand($"DROP SCHEMA IF EXISTS \"{schema}\" CASCADE", connection);
            await command.ExecuteNonQueryAsync();
        }
    }
}
