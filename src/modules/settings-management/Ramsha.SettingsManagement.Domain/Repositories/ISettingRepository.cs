using Ramsha.Common.Domain;

namespace Ramsha.SettingsManagement.Domain;

/// <summary>
/// Repository contract for persisting <see cref="Setting"/> overrides.
/// </summary>
public interface ISettingRepository : IRepository<Setting, Guid>
{
    /// <summary>Flushes pending changes so persistence constraints and concurrency tokens are validated immediately.</summary>
    // Persistence implementations may translate constraint/concurrency failures here.
    Task FlushAsync() => Task.CompletedTask;
}
