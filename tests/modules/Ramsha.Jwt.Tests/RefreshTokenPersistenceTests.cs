using Microsoft.AspNetCore.Builder;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Ramsha.Jwt.Domain;
using Ramsha.Jwt.Persistence;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.Tests;

public class RefreshTokenPersistenceTests
{
    private static async Task<(SqliteConnection Connection, WebApplication App)> CreateFixtureAsync()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var builder = WebApplication.CreateBuilder();
        builder.Configuration[$"ConnectionStrings:{JwtDbContextConstants.ConnectionStringName}"] = "Data Source=:memory:";
        builder.Services.AddRamsha(r => r.AddModule<JwtPersistenceModule>());
        builder.Services.AddScoped(_ => new DbContextOptionsBuilder<JwtDbContext>().UseSqlite(connection).Options);
        var app = builder.Build();

        using var initScope = app.Services.CreateScope();
        await initScope.ServiceProvider.GetRequiredService<JwtDbContext>().Database.EnsureCreatedAsync();
        return (connection, app);
    }

    [Fact]
    public async Task GetAllActiveForUser_returns_only_unrevoked_unexpired_tokens_for_that_user()
    {
        var (connection, app) = await CreateFixtureAsync();
        await using var _ = connection;
        await using var __ = app;

        using (var writeScope = app.Services.CreateScope())
        {
            var uowManager = writeScope.ServiceProvider.GetRequiredService<IUnitOfWorkManager>();
            var manager = writeScope.ServiceProvider.GetRequiredService<RefreshTokenManager>();

            using var uow = uowManager.Begin(new UnitOfWorkOptions { IsTransactional = true });
            var active = await manager.CreateAsync("user-1", "active-token", DateTime.UtcNow.AddHours(1));
            var revoked = await manager.CreateAsync("user-1", "revoked-token", DateTime.UtcNow.AddHours(1));
            var expired = await manager.CreateAsync("user-1", "expired-token", DateTime.UtcNow.AddHours(-1));
            var revokedAndExpired = await manager.CreateAsync("user-1", "revoked-expired-token", DateTime.UtcNow.AddHours(-1));
            await manager.CreateAsync("user-2", "other-user-token", DateTime.UtcNow.AddHours(1));

            await manager.RevokeAsync(revoked);
            await manager.RevokeAsync(revokedAndExpired);
            await uow.CompleteAsync();

            Assert.True(active.IsActive);
            Assert.True(revoked.IsRevoked);
            Assert.False(revoked.IsActive);
            Assert.True(expired.IsExpired);
            Assert.False(expired.IsActive);
        }

        using (var readScope = app.Services.CreateScope())
        {
            var readRepo = readScope.ServiceProvider.GetRequiredService<IRefreshTokenRepository>();
            var activeTokens = await readRepo.GetAllActiveForUser("user-1");

            var single = Assert.Single(activeTokens);
            Assert.Equal(RefreshTokenHash.Hash("active-token"), single.Token);
            Assert.True(single.IsTokenHashed);
            Assert.True(single.IsActive);
        }
    }

    [Fact]
    public async Task RevokeAsync_persists_revocation_and_removes_token_from_active_list()
    {
        var (connection, app) = await CreateFixtureAsync();
        await using var _ = connection;
        await using var __ = app;

        using (var createScope = app.Services.CreateScope())
        {
            var uowManager = createScope.ServiceProvider.GetRequiredService<IUnitOfWorkManager>();
            var manager = createScope.ServiceProvider.GetRequiredService<RefreshTokenManager>();
            using var uow = uowManager.Begin(new UnitOfWorkOptions { IsTransactional = true });
            await manager.CreateAsync("user-9", "token-to-revoke", DateTime.UtcNow.AddHours(2));
            await uow.CompleteAsync();
        }

        using (var revokeScope = app.Services.CreateScope())
        {
            var uowManager = revokeScope.ServiceProvider.GetRequiredService<IUnitOfWorkManager>();
            var repo = revokeScope.ServiceProvider.GetRequiredService<IRefreshTokenRepository>();
            var manager = revokeScope.ServiceProvider.GetRequiredService<RefreshTokenManager>();
            using var uow = uowManager.Begin(new UnitOfWorkOptions { IsTransactional = true });
            var found = await repo.FindAsync(x => x.Token == "token-to-revoke");
            Assert.NotNull(found);
            await manager.RevokeAsync(found);
            var revokedOn = found.RevokedOn;
            Assert.NotNull(revokedOn);
            await manager.RevokeAsync(found);
            Assert.Equal(revokedOn, found.RevokedOn);
            await uow.CompleteAsync();
        }

        using (var verifyScope = app.Services.CreateScope())
        {
            var repo = verifyScope.ServiceProvider.GetRequiredService<IRefreshTokenRepository>();
            var persisted = await repo.FindAsync(x => x.Token == "token-to-revoke");
            Assert.NotNull(persisted);
            Assert.True(persisted.IsRevoked);
            Assert.False(persisted.IsActive);
            Assert.NotNull(persisted.RevokedOn);
            Assert.Empty(await repo.GetAllActiveForUser("user-9"));
        }
    }

    [Fact]
    public async Task Revocation_persists_a_detached_token_without_an_explicit_unit_of_work()
    {
        var (connection, app) = await CreateFixtureAsync();
        await using var _ = connection;
        await using var __ = app;
        using (var scope = app.Services.CreateScope())
        {
            var manager = scope.ServiceProvider.GetRequiredService<RefreshTokenManager>();
            await manager.CreateAsync("user-1", "detached", DateTime.UtcNow.AddHours(1));
        }

        RamshaRefreshToken detached;
        using (var scope = app.Services.CreateScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<IRefreshTokenRepository>();
            detached = (await repository.FindAsync(x => x.Token == "detached"))!;
        }

        using (var scope = app.Services.CreateScope())
        {
            var manager = scope.ServiceProvider.GetRequiredService<RefreshTokenManager>();
            await manager.RevokeAsync(detached);
            Assert.True(detached.IsRevoked);
        }

        using (var scope = app.Services.CreateScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<IRefreshTokenRepository>();
            Assert.True((await repository.FindAsync(x => x.Token == "detached"))!.IsRevoked);
            Assert.Empty(await repository.GetAllActiveForUser("user-1"));
        }
    }

    [Fact]
    public async Task GetAllActiveForUser_returns_empty_for_unknown_user_and_FindAsync_returns_null_for_missing_token()
    {
        var (connection, app) = await CreateFixtureAsync();
        await using var _ = connection;
        await using var __ = app;

        using var scope = app.Services.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IRefreshTokenRepository>();

        Assert.Empty(await repo.GetAllActiveForUser("does-not-exist"));
        Assert.Null(await repo.FindAsync(x => x.Token == "missing"));
    }

    [Fact]
    public async Task Rotation_persists_revocation_and_replacement_without_affecting_other_sessions()
    {
        var (connection, app) = await CreateFixtureAsync();
        await using var _ = connection;
        await using var __ = app;

        using (var scope = app.Services.CreateScope())
        {
            var work = scope.ServiceProvider.GetRequiredService<IUnitOfWorkManager>();
            var manager = scope.ServiceProvider.GetRequiredService<RefreshTokenManager>();
            using var uow = work.Begin(new UnitOfWorkOptions { IsTransactional = true });
            await manager.CreateAsync("user-1", "old", DateTime.UtcNow.AddHours(1));
            await manager.CreateAsync("user-1", "other-session", DateTime.UtcNow.AddHours(1));
            await manager.CreateAsync("user-2", "other-user", DateTime.UtcNow.AddHours(1));
            await uow.CompleteAsync();
        }

        using (var scope = app.Services.CreateScope())
        {
            var work = scope.ServiceProvider.GetRequiredService<IUnitOfWorkManager>();
            var repo = scope.ServiceProvider.GetRequiredService<IRefreshTokenRepository>();
            var manager = scope.ServiceProvider.GetRequiredService<RefreshTokenManager>();
            using var uow = work.Begin(new UnitOfWorkOptions { IsTransactional = true });
            var old = await repo.FindAsync(x => x.Token == "old");
            Assert.NotNull(old);
            var replacement = await manager.RotateAsync(old, "replacement", DateTime.UtcNow.AddHours(2));
            Assert.NotNull(replacement);
            Assert.True(old.IsRevoked);
            Assert.Null(await manager.RotateAsync(old, "replay", DateTime.UtcNow.AddHours(2)));
            await uow.CompleteAsync();
        }

        using (var scope = app.Services.CreateScope())
        {
            var repo = scope.ServiceProvider.GetRequiredService<IRefreshTokenRepository>();
            var old = await repo.FindAsync(x => x.Token == "old");
            Assert.NotNull(old);
            Assert.True(old.IsRevoked);
            var replacement = await repo.FindAsync(x => x.Token == "replacement");
            Assert.NotNull(replacement);
            Assert.True(replacement.IsActive);
            Assert.Null(await repo.FindAsync(x => x.Token == "replay"));
            var active = await repo.GetAllActiveForUser("user-1");
            Assert.Equal(new[] { RefreshTokenHash.Hash("other-session"), RefreshTokenHash.Hash("replacement") }.OrderBy(x => x),
                active.Select(x => x.Token).OrderBy(x => x));
            Assert.Equal(RefreshTokenHash.Hash("other-user"), Assert.Single(await repo.GetAllActiveForUser("user-2")).Token);
        }
    }

    [Fact]
    public async Task Stale_concurrent_rotation_cannot_consume_the_same_token_twice()
    {
        var (connection, app) = await CreateFixtureAsync();
        await using var _ = connection;
        await using var __ = app;

        using (var scope = app.Services.CreateScope())
        {
            var work = scope.ServiceProvider.GetRequiredService<IUnitOfWorkManager>();
            var manager = scope.ServiceProvider.GetRequiredService<RefreshTokenManager>();
            using var uow = work.Begin(new UnitOfWorkOptions { IsTransactional = true });
            await manager.CreateAsync("user-1", "old", DateTime.UtcNow.AddHours(1));
            await uow.CompleteAsync();
        }

        RamshaRefreshToken stale1;
        RamshaRefreshToken stale2;
        using (var scope = app.Services.CreateScope())
        {
            var repo = scope.ServiceProvider.GetRequiredService<IRefreshTokenRepository>();
            stale1 = (await repo.FindAsync(x => x.Token == "old"))!;
            stale2 = (await repo.ReadOnlyAsync(x => x.Token == "old"))!;
            Assert.NotSame(stale1, stale2);
            Assert.True(stale1.IsActive);
            Assert.True(stale2.IsActive);
        }

        using (var scope = app.Services.CreateScope())
        {
            var manager = scope.ServiceProvider.GetRequiredService<RefreshTokenManager>();
            Assert.NotNull(await manager.RotateAsync(stale1, "winner", DateTime.UtcNow.AddHours(1)));
        }

        using (var scope = app.Services.CreateScope())
        {
            var work = scope.ServiceProvider.GetRequiredService<IUnitOfWorkManager>();
            var manager = scope.ServiceProvider.GetRequiredService<RefreshTokenManager>();
            using var uow = work.Begin(new UnitOfWorkOptions { IsTransactional = true });
            Assert.Null(await manager.RotateAsync(stale2, "loser", DateTime.UtcNow.AddHours(1)));
            await uow.CompleteAsync();
        }

        using (var scope = app.Services.CreateScope())
        {
            var repo = scope.ServiceProvider.GetRequiredService<IRefreshTokenRepository>();
            Assert.True((await repo.FindAsync(x => x.Token == "old"))!.IsRevoked);
            Assert.Equal(RefreshTokenHash.Hash("winner"), Assert.Single(await repo.GetAllActiveForUser("user-1")).Token);
            Assert.Null(await repo.FindAsync(x => x.Token == "loser"));
        }
    }

    [Fact]
    public async Task Replacement_failure_rolls_back_old_token_revocation()
    {
        var (connection, app) = await CreateFixtureAsync();
        await using var _ = connection;
        await using var __ = app;

        using (var scope = app.Services.CreateScope())
        {
            var work = scope.ServiceProvider.GetRequiredService<IUnitOfWorkManager>();
            var manager = scope.ServiceProvider.GetRequiredService<RefreshTokenManager>();
            using var uow = work.Begin(new UnitOfWorkOptions { IsTransactional = true });
            await manager.CreateAsync("user-1", "old", DateTime.UtcNow.AddHours(1));
            await manager.CreateAsync("user-2", "duplicate", DateTime.UtcNow.AddHours(1));
            await uow.CompleteAsync();
        }

        using (var scope = app.Services.CreateScope())
        {
            var work = scope.ServiceProvider.GetRequiredService<IUnitOfWorkManager>();
            var repo = scope.ServiceProvider.GetRequiredService<IRefreshTokenRepository>();
            var manager = scope.ServiceProvider.GetRequiredService<RefreshTokenManager>();
            using var uow = work.Begin(new UnitOfWorkOptions { IsTransactional = true });
            var old = await repo.FindAsync(x => x.Token == "old");
            Assert.NotNull(old);
            await Assert.ThrowsAsync<DbUpdateException>(() => manager.RotateAsync(old, "duplicate", DateTime.UtcNow.AddHours(1)));
            Assert.True(uow.IsRolledBack);
            Assert.True(old.IsActive);
        }

        using (var scope = app.Services.CreateScope())
        {
            var repo = scope.ServiceProvider.GetRequiredService<IRefreshTokenRepository>();
            Assert.True((await repo.FindAsync(x => x.Token == "old"))!.IsActive);
            Assert.Equal(RefreshTokenHash.Hash("old"), Assert.Single(await repo.GetAllActiveForUser("user-1")).Token);
            Assert.Equal(RefreshTokenHash.Hash("duplicate"), Assert.Single(await repo.GetAllActiveForUser("user-2")).Token);
        }
    }

    [Fact]
    public async Task New_tokens_are_persisted_as_sha256_and_digest_values_cannot_be_used_as_bearers()
    {
        var (connection, app) = await CreateFixtureAsync();
        await using var _ = connection;
        await using var __ = app;
        const string raw = "opaque-refresh-token";
        var hash = RefreshTokenHash.Hash(raw);

        using (var scope = app.Services.CreateScope())
        {
            var manager = scope.ServiceProvider.GetRequiredService<RefreshTokenManager>();
            var issued = await manager.CreateAsync("user-1", raw, DateTime.UtcNow.AddDays(1));
            Assert.Equal(raw, issued.Token);
            Assert.True(issued.IsTokenHashed);
            Assert.True(issued.Matches(raw));
            Assert.False(issued.Matches(hash));
        }

        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<JwtDbContext>();
            var stored = await db.RefreshTokens.AsNoTracking().SingleAsync();
            Assert.Equal(hash, stored.Token);
            Assert.True(stored.IsTokenHashed);
            Assert.NotEqual(raw, stored.Token);
        }

        using (var scope = app.Services.CreateScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<IRefreshTokenRepository>();
            Assert.NotNull(await repository.FindByTokenAsync(raw));
            Assert.NotNull(await repository.FindAsync(x => x.Token == raw));
            Assert.NotNull(await repository.ReadOnlyAsync(x => x.Token == raw));
            Assert.Null(await repository.FindByTokenAsync(hash));
            Assert.Null(await repository.FindAsync(x => x.Token == hash));
        }
    }

    [Fact]
    public async Task Revoking_a_detached_legacy_token_upgrades_it_without_replacing_the_tracked_entity()
    {
        var (connection, app) = await CreateFixtureAsync();
        await using var _ = connection;
        await using var __ = app;
        const string raw = "detached-legacy";
        using (var scope = app.Services.CreateScope())
        {
            await SeedLegacyAsync(scope.ServiceProvider.GetRequiredService<JwtDbContext>(), "user-1", raw);
        }

        RamshaRefreshToken detached;
        using (var scope = app.Services.CreateScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<IRefreshTokenRepository>();
            detached = (await repository.ReadOnlyAsync(x => x.Token == raw))!;
        }

        using (var scope = app.Services.CreateScope())
        {
            var work = scope.ServiceProvider.GetRequiredService<IUnitOfWorkManager>();
            using var unit = work.Begin(new() { IsTransactional = true });
            var repository = scope.ServiceProvider.GetRequiredService<IRefreshTokenRepository>();
            var tracked = (await repository.FindByTokenAsync(raw))!;
            Assert.NotSame(detached, tracked);
            await scope.ServiceProvider.GetRequiredService<RefreshTokenManager>().RevokeAsync(detached);
            Assert.True(tracked.IsRevoked);
            Assert.True(detached.IsRevoked);
            Assert.True(tracked.IsTokenHashed);
            await unit.CompleteAsync();
        }

        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<JwtDbContext>();
            var stored = await db.RefreshTokens.AsNoTracking().SingleAsync();
            Assert.Equal(RefreshTokenHash.Hash(raw), stored.Token);
            Assert.True(stored.IsRevoked);
        }
    }

    [Fact]
    public async Task Legacy_plaintext_tokens_remain_usable_and_are_upgraded_in_batches()
    {
        var (connection, app) = await CreateFixtureAsync();
        await using var _ = connection;
        await using var __ = app;
        const string first = "legacy-first";
        const string second = "legacy-second";
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<JwtDbContext>();
            await SeedLegacyAsync(db, "user-1", first);
            await SeedLegacyAsync(db, "user-2", second);
        }

        using (var scope = app.Services.CreateScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<IRefreshTokenRepository>();
            var found = await repository.FindByTokenAsync(first);
            Assert.NotNull(found);
            Assert.False(found.IsTokenHashed);
            Assert.True(found.Matches(first));
            Assert.Equal(1, await repository.UpgradeLegacyTokensAsync(1));
            Assert.Equal(1, await repository.UpgradeLegacyTokensAsync(1));
            Assert.Equal(0, await repository.UpgradeLegacyTokensAsync(1));
        }

        using (var scope = app.Services.CreateScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<IRefreshTokenRepository>();
            Assert.Equal(RefreshTokenHash.Hash(first), (await repository.FindByTokenAsync(first))!.Token);
            Assert.Equal(RefreshTokenHash.Hash(second), (await repository.FindByTokenAsync(second))!.Token);
            Assert.Null(await repository.FindByTokenAsync(RefreshTokenHash.Hash(first)));
        }
    }

    [Fact]
    public async Task Rotating_a_legacy_token_upgrades_it_atomically_and_keeps_the_replacement_hashed()
    {
        var (connection, app) = await CreateFixtureAsync();
        await using var _ = connection;
        await using var __ = app;
        const string legacy = "legacy-rotation";
        const string replacement = "replacement-token";
        using (var scope = app.Services.CreateScope())
        {
            await SeedLegacyAsync(scope.ServiceProvider.GetRequiredService<JwtDbContext>(), "user-1", legacy);
        }

        using (var scope = app.Services.CreateScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<IRefreshTokenRepository>();
            var manager = scope.ServiceProvider.GetRequiredService<RefreshTokenManager>();
            var current = (await repository.FindByTokenAsync(legacy))!;
            Assert.NotNull(await manager.RotateAsync(current, replacement, DateTime.UtcNow.AddDays(1)));
        }

        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<JwtDbContext>();
            var rows = await db.RefreshTokens.AsNoTracking().ToListAsync();
            Assert.Equal(2, rows.Count);
            Assert.All(rows, row => Assert.True(row.IsTokenHashed));
            Assert.True(rows.Single(row => row.Token == RefreshTokenHash.Hash(legacy)).IsRevoked);
            Assert.True(rows.Single(row => row.Token == RefreshTokenHash.Hash(replacement)).IsActive);
        }
    }

    [Fact]
    public async Task Cleanup_removes_only_expired_or_revoked_rows_older_than_the_retention_cutoff()
    {
        var (connection, app) = await CreateFixtureAsync();
        await using var _ = connection;
        await using var __ = app;
        var now = DateTime.UtcNow;
        var cutoff = now.AddDays(-7);
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<JwtDbContext>();
            await SeedLegacyAsync(db, "active", "active", now.AddDays(1));
            await SeedLegacyAsync(db, "old-expired", "old-expired", cutoff.AddSeconds(-1));
            await SeedLegacyAsync(db, "recent-expired", "recent-expired", cutoff.AddSeconds(1));
            await SeedLegacyAsync(db, "old-revoked", "old-revoked", now.AddDays(1), cutoff.AddSeconds(-1));
            await SeedLegacyAsync(db, "recent-revoked", "recent-revoked", now.AddDays(1), cutoff.AddSeconds(1));
        }

        using (var scope = app.Services.CreateScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<IRefreshTokenRepository>();
            Assert.Equal(1, await repository.CleanupAsync(cutoff, 1));
            Assert.Equal(1, await repository.CleanupAsync(cutoff, 1));
            Assert.Equal(0, await repository.CleanupAsync(cutoff, 1));
        }

        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<JwtDbContext>();
            var remaining = await db.RefreshTokens.AsNoTracking().Select(x => x.UserId).ToListAsync();
            Assert.Equal(new[] { "active", "recent-expired", "recent-revoked" }.OrderBy(x => x), remaining.OrderBy(x => x));
        }
    }

    [Fact]
    public async Task Maintenance_service_migrates_active_legacy_rows_and_cleans_old_rows()
    {
        var (connection, app) = await CreateFixtureAsync();
        await using var _ = connection;
        await using var __ = app;
        var now = DateTime.UtcNow;
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<JwtDbContext>();
            await SeedLegacyAsync(db, "active", "legacy-active", now.AddDays(1));
            await SeedLegacyAsync(db, "expired", "legacy-expired", now.AddDays(-8));
        }

        var options = Options.Create(new RefreshTokenMaintenanceOptions { BatchSize = 1, Retention = TimeSpan.FromDays(7) });
        var service = new RefreshTokenMaintenanceService(app.Services.GetRequiredService<IServiceScopeFactory>(), options,
            NullLogger<RefreshTokenMaintenanceService>.Instance);
        await service.RunOnceAsync();

        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<JwtDbContext>();
            var active = Assert.Single(await db.RefreshTokens.AsNoTracking().ToListAsync());
            Assert.Equal("active", active.UserId);
            Assert.Equal(RefreshTokenHash.Hash("legacy-active"), active.Token);
        }
        Assert.Contains(app.Services.GetServices<IHostedService>(), hosted => hosted is RefreshTokenMaintenanceService);
    }

    [Fact]
    public void Maintenance_options_reject_invalid_interval_retention_and_batch_size()
    {
        var options = new RefreshTokenMaintenanceOptions();
        options.Validate();
        options.Interval = TimeSpan.Zero;
        Assert.Throws<ArgumentOutOfRangeException>(options.Validate);
        options.Interval = TimeSpan.FromHours(1);
        options.Retention = TimeSpan.FromSeconds(-1);
        Assert.Throws<ArgumentOutOfRangeException>(options.Validate);
        options.Retention = TimeSpan.Zero;
        options.BatchSize = 0;
        Assert.Throws<ArgumentOutOfRangeException>(options.Validate);
    }

    private static Task<int> SeedLegacyAsync(JwtDbContext db, string userId, string token, DateTime? expires = null, DateTime? revoked = null)
        => db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO RamshaRefreshTokens (UserId, Token, ExpiresOn, CreatedOn, RevokedOn) VALUES ({userId}, {token}, {expires ?? DateTime.UtcNow.AddDays(1)}, {DateTime.UtcNow}, {revoked})");

    [Fact]
    public async Task Refresh_token_model_enforces_uniqueness_and_uses_revocation_as_concurrency_token()
    {
        var (connection, app) = await CreateFixtureAsync();
        await using var _ = connection;
        await using var __ = app;
        using var scope = app.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<JwtDbContext>();
        var entity = context.Model.FindEntityType(typeof(RamshaRefreshToken));
        Assert.NotNull(entity);
        Assert.True(entity.FindProperty(nameof(RamshaRefreshToken.RevokedOn))!.IsConcurrencyToken);
        Assert.Contains(entity.GetIndexes(), index => index.IsUnique && index.Properties.Single().Name == nameof(RamshaRefreshToken.Token));
    }
}
