using Microsoft.Extensions.DependencyInjection;
using Moq;
using Ramsha.Settings;
using Ramsha.SettingsManagement.Contracts;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.Tests;

public sealed partial class SettingsTests
{
    [Fact]
    public async Task Owner_guards_apply_to_writes_null_resets_deletes_and_editor_capabilities()
    {
        var guard = new Mock<ISettingMutationGuard>();
        guard.Setup(x => x.AuthorizeAsync(It.Is<SettingDefinition>(d => d.Name == "Flag"), "G", "", It.IsAny<bool>()))
            .ThrowsAsync(new RamshaErrorException((RamshaResultStatus)403));
        using var database = new Database(configure: services => services.AddSingleton(guard.Object));
        database.SignIn("admin", admin: true);
        await database.Manager.SetAsync("Flag", false, "G", null); // Trusted domain API, not the application boundary.
        var service = database.Services.GetRequiredService<ISettingsService>();
        await Error(403, () => service.SetAsync("Flag", Value("true", "G", null)));
        await Error(403, () => service.SetAsync("Flag", Value("null", "G", null)));
        await Error(403, () => service.DeleteAsync("Flag", "G", null));
        var item = (await service.GetEditorAsync("G", null)).Settings.Single(x => x.Definition.Name == "Flag");
        Assert.False(item.CanEdit); Assert.False(item.CanReset);
        Assert.Equal(false, await database.Manager.GetValueAsync<bool>("Flag", "G", null));
        guard.Verify(x => x.AuthorizeAsync(It.Is<SettingDefinition>(d => d.Name == "Flag"), "G", "", true), Times.AtLeast(2));
    }

    [Fact]
    public async Task Setting_observers_run_after_commit_not_rollback_and_receive_no_secret_plaintext()
    {
        var changes = new List<SettingChange>();
        var observer = new Mock<ISettingChangeObserver>();
        observer.Setup(x => x.OnCommittedAsync(It.IsAny<SettingChange>()))
            .Callback<SettingChange>(changes.Add).Returns(Task.CompletedTask);
        using var database = new Database(configure: services => services.AddSingleton(observer.Object));
        await database.Manager.SetAsync("Flag", false, "G", null);
        Assert.Equal("false", Assert.Single(changes).ValueJson);
        using (var transaction = database.Services.GetRequiredService<IUnitOfWorkManager>().Begin(new() { IsTransactional = true }, requiresNew: true))
        {
            await database.Manager.SetAsync("Flag", true, "G", null);
            Assert.Single(changes);
            await transaction.RollbackAsync();
        }
        Assert.Single(changes);
        await database.Manager.SetAsync<string>("Secret", "not-for-observers", "G", null);
        Assert.Null(changes.Last().ValueJson);
        await database.Manager.DeleteAsync("Flag", "G", null);
        Assert.True(changes.Last().IsReset);
    }
}
