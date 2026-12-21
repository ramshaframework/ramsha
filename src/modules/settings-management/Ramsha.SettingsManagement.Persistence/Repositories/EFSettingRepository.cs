using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Ramsha.EntityFrameworkCore;
using Ramsha.SettingsManagement.Domain;
using Ramsha.SettingsManagement.Shared;

namespace Ramsha.SettingsManagement.Persistence;

/// <summary>
/// EF Core repository implementation for <see cref="Setting"/> entities with conflict translation on flush.
/// </summary>
public class EFSettingRepository : EFCoreRepository<ISettingsManagementDbContext, Setting, Guid>, ISettingRepository
{
    /// <inheritdoc />
    public async Task FlushAsync()
    {
        var context = await GetDbContextAsync();
        try
        {
            await context.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new RamshaErrorException((RamshaResultStatus)409).WithLocalizedMessage<RamshaSettingsManagementResource>(SettingsManagementMessageKeys.TheSettingWasChangedByAnotherRequestReloadAndRetry);
        }
        catch (DbUpdateException exception) when (IsUniqueConflict(exception.InnerException))
        {
            throw new RamshaErrorException((RamshaResultStatus)409).WithLocalizedMessage<RamshaSettingsManagementResource>(SettingsManagementMessageKeys.AConcurrentSettingWriteConflictedReloadAndRetry);
        }
    }

    private static bool IsUniqueConflict(Exception? error)
    {
        if (error is not DbException)
        {
            return false;
        }

        var type = error.GetType();
        return type.GetProperty("SqlState")?.GetValue(error) as string == "23505"
            || type.GetProperty("Number")?.GetValue(error) is int number && number is 2601 or 2627
            || type.GetProperty("SqliteExtendedErrorCode")?.GetValue(error) is int code && code is 1555 or 2067;
    }
}
