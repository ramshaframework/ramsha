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
    [Fact]
    public async Task GetAllActiveForUser_returns_only_unrevoked_unexpired_tokens_for_that_user()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var builder = WebApplication.CreateBuilder();
        builder.Configuration[$"ConnectionStrings:{JwtDbContextConstants.ConnectionStringName}"] = "Data Source=:memory:";
        builder.Services.AddRamsha(r => r.AddModule<JwtPersistenceModule>());
        builder.Services.AddScoped(_ => new DbContextOptionsBuilder<JwtDbContext>().UseSqlite(connection).Options);
        await using var app = builder.Build();

        using (var initScope = app.Services.CreateScope())
            await initScope.ServiceProvider.GetRequiredService<JwtDbContext>().Database.EnsureCreatedAsync();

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
}
