using Microsoft.EntityFrameworkCore;
using Moq;
using Microsoft.Extensions.DependencyInjection;
using Ramsha.Caching;
using Ramsha.Translations.Application;
using Ramsha.UnitOfWork.Abstractions;
using Ramsha.Localization;
using Ramsha.Translations.Domain;

namespace Ramsha.Tests;

public class TranslationCacheTests
{
    [Fact]
    public async Task New_and_updated_values_persist_and_invalidation_runs_after_commit()
    {
        using var test = new TranslationTestDatabase();
        await test.Manager.Create("ar");
        test.Order.Clear();
        Assert.True((await test.TextManager.SetAsync("Hello", "first", "App", "ar")).Succeeded);
        Assert.Equal(new[] { "commit", "invalidate" }, test.Order);
        test.Order.Clear();
        Assert.True((await test.TextManager.SetAsync("Hello", "second", "App", "ar")).Succeeded);
        Assert.Equal(new[] { "commit", "invalidate" }, test.Order);
        await using var db = test.OpenContext();
        Assert.Equal("second", (await db.Set<Translation>().SingleAsync()).Value);
    }

    [Fact]
    public async Task Restore_deletes_only_the_local_override_and_invalidates_after_commit()
    {
        using var test = new TranslationTestDatabase();
        await test.Manager.Create("ar");
        await test.Manager.Create("en");
        await test.TextManager.SetAsync("Hello", "Arabic override", "App", "ar");
        await test.TextManager.SetAsync("Hello", "English override", "App", "en");
        test.Order.Clear();
        Assert.True((await test.TextManager.RestoreAsync("App", "ar", "Hello")).Succeeded);
        Assert.Equal(new[] { "commit", "invalidate" }, test.Order);
        await using var db = test.OpenContext();
        Assert.Equal("en", (await db.Set<Translation>().SingleAsync()).Culture);
        Assert.True((await test.TextManager.RestoreAsync("App", "ar", "Hello")).Succeeded);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Failed_restore_rolls_back_and_does_not_invalidate(bool failCommit)
    {
        using var test = new TranslationTestDatabase();
        await test.Manager.Create("ar");
        await test.TextManager.SetAsync("Hello", "override", "App", "ar");
        test.Order.Clear();
        test.FailAfterSave = !failCommit;
        test.FailCommit = failCommit;
        await Assert.ThrowsAsync<InvalidOperationException>(() => test.TextManager.RestoreAsync("App", "ar", "Hello"));
        Assert.Empty(test.Order);
        await using var db = test.OpenContext();
        Assert.Single(await db.Set<Translation>().ToListAsync());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Save_or_commit_failure_never_invalidates_and_rolls_back(bool failCommit)
    {
        using var test = new TranslationTestDatabase();
        await test.Manager.Create("ar");
        test.FailCommit = failCommit;
        test.FailAfterSave = !failCommit;
        test.Order.Clear();
        await Assert.ThrowsAsync<InvalidOperationException>(() => test.TextManager.SetAsync("Hello", "new", "App", "ar"));
        Assert.Empty(test.Order);
        test.Cache.Verify(c => c.RemoveByTagAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        await using var db = test.OpenContext();
        Assert.Empty(await db.Set<Translation>().ToListAsync());
    }

    [Fact]
    public async Task Invalid_resource_language_and_key_do_not_create_translations()
    {
        using var test = new TranslationTestDatabase();
        await test.Manager.Create("ar");
        Assert.False((await test.TextManager.SetAsync("Hello", "new", "Missing", "ar")).Succeeded);
        Assert.False((await test.TextManager.SetAsync("Hello", "new", "App", "en")).Succeeded);
        Assert.False((await test.TextManager.SetAsync(" ", "new", "App", "ar")).Succeeded);
        await using var db = test.OpenContext();
        Assert.Empty(await db.Set<Translation>().ToListAsync());
    }
    [Fact]
    public async Task Repeated_resource_events_register_only_one_post_commit_invalidation()
    {
        using var services = new ServiceCollection().BuildServiceProvider();
        using var uow = new Ramsha.UnitOfWork.UnitOfWork(services);
        var manager = new Mock<IUnitOfWorkManager>();
        manager.SetupGet(m => m.Current).Returns(uow);
        var cache = new Mock<IRamshaCache>();
        cache.Setup(c => c.RemoveByTagAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).Returns(ValueTask.CompletedTask);
        var handler = new TranslationValueUpdatedDomainEventHandler(cache.Object, manager.Object);
        var message = new TranslationValueUpdatedDomainEvent(new Translation("Hello", "App", "ar"));
        await handler.HandleAsync(message);
        await handler.HandleAsync(message);
        cache.Verify(c => c.RemoveByTagAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        await uow.CompleteAsync();
        cache.Verify(c => c.RemoveByTagAsync(RamshaResourcesLoader.ResourceTagPrefix + "App", CancellationToken.None), Times.Once);
    }

}
