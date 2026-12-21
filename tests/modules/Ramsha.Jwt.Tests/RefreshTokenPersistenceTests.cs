using Microsoft.AspNetCore.Builder;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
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
            Assert.Equal("active-token", single.Token);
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
}
