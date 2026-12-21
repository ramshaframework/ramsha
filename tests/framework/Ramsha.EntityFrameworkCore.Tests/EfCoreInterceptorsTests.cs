using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Moq;
using Ramsha.Common.Domain;
using Ramsha.EntityFrameworkCore;
using Ramsha.Security.Users;

namespace Ramsha.Tests;

public class EfCoreInterceptorsTests
{
    private sealed class AuditedItem : Entity<int>, IAudit, ISoftDelete
    {
        public string Name { get; set; } = string.Empty;
        public string? CreatedBy { get; set; }
        public DateTime CreationDate { get; set; }
        public string? UpdatedBy { get; set; }
        public DateTime? LastUpdateDate { get; set; }
        public string? DeletedBy { get; set; }
        public DateTime? DeletionDate { get; set; }
    }

    private sealed class InterceptorTestDbContext(DbContextOptions<InterceptorTestDbContext> options) : DbContext(options)
    {
        public DbSet<AuditedItem> Items => Set<AuditedItem>();
    }

    private static (SqliteConnection Connection, InterceptorTestDbContext Context, Mock<ICurrentUser> User) CreateFixture(string? initialUserId)
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();

        var user = new Mock<ICurrentUser>();
        user.SetupGet(u => u.Id).Returns(initialUserId);

        var options = new DbContextOptionsBuilder<InterceptorTestDbContext>()
            .UseSqlite(connection)
            .AddInterceptors(
                new EntityCreationInterceptor(user.Object),
                new EntityModificationInterceptor(user.Object),
                new SoftDeleteInterceptor(user.Object))
            .Options;

        var context = new InterceptorTestDbContext(options);
        context.Database.EnsureCreated();
        return (connection, context, user);
    }

    [Fact]
    public async Task EntityCreationInterceptor_sets_creation_audit_fields_on_add()
    {
        var (connection, context, _) = CreateFixture("creator-1");
        await using var _ = connection;
        await using var __ = context;

        var before = DateTime.UtcNow.AddSeconds(-1);
        var item = new AuditedItem { Name = "created" };
        context.Items.Add(item);
        await context.SaveChangesAsync();
        var after = DateTime.UtcNow.AddSeconds(1);

        Assert.Equal("creator-1", item.CreatedBy);
        Assert.InRange(item.CreationDate, before, after);
        Assert.Null(item.UpdatedBy);
        Assert.Null(item.LastUpdateDate);
        Assert.Null(item.DeletedBy);
        Assert.Null(item.DeletionDate);
    }

    [Fact]
    public async Task EntityModificationInterceptor_sets_modification_fields_without_overwriting_creation_fields()
    {
        var (connection, context, user) = CreateFixture("creator-1");
        await using var _ = connection;
        await using var __ = context;

        var item = new AuditedItem { Name = "v1" };
        context.Items.Add(item);
        await context.SaveChangesAsync();
        var createdAt = item.CreationDate;

        user.SetupGet(u => u.Id).Returns("editor-2");
        item.Name = "v2";
        var before = DateTime.UtcNow.AddSeconds(-1);
        await context.SaveChangesAsync();
        var after = DateTime.UtcNow.AddSeconds(1);

        Assert.Equal("creator-1", item.CreatedBy);
        Assert.Equal(createdAt, item.CreationDate);
        Assert.Equal("editor-2", item.UpdatedBy);
        Assert.NotNull(item.LastUpdateDate);
        Assert.InRange(item.LastUpdateDate.Value, before, after);
    }

    [Fact]
    public async Task SoftDeleteInterceptor_converts_delete_to_update_and_preserves_row()
    {
        var (connection, context, user) = CreateFixture("creator-1");
        await using var _ = connection;
        await using var __ = context;

        var item = new AuditedItem { Name = "to-delete" };
        context.Items.Add(item);
        await context.SaveChangesAsync();

        user.SetupGet(u => u.Id).Returns("deleter-3");
        context.Items.Remove(item);
        var before = DateTime.UtcNow.AddSeconds(-1);
        await context.SaveChangesAsync();
        var after = DateTime.UtcNow.AddSeconds(1);

        var persisted = await context.Items.AsNoTracking().SingleAsync();
        Assert.Equal("to-delete", persisted.Name);
        Assert.Equal("deleter-3", persisted.DeletedBy);
        Assert.NotNull(persisted.DeletionDate);
        Assert.InRange(persisted.DeletionDate.Value, before, after);
    }

    [Fact]
    public async Task Interceptors_allow_null_current_user_id()
    {
        var (connection, context, _) = CreateFixture(null);
        await using var _ = connection;
        await using var __ = context;

        var item = new AuditedItem { Name = "anonymous" };
        context.Items.Add(item);
        await context.SaveChangesAsync();

        Assert.Null(item.CreatedBy);
        Assert.NotEqual(default, item.CreationDate);

        context.Items.Remove(item);
        await context.SaveChangesAsync();

        Assert.Null(item.DeletedBy);
        Assert.NotNull(item.DeletionDate);
    }
}
