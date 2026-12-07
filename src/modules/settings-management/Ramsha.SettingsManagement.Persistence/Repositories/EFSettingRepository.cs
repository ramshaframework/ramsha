using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Ramsha.EntityFrameworkCore;
using Ramsha.SettingsManagement.Domain;

namespace Ramsha.SettingsManagement.Persistence;

public class EFSettingRepository : EFCoreRepository<ISettingsManagementDbContext, Setting, Guid>, ISettingRepository
{
    public async Task FlushAsync()
    {
        var context = await GetDbContextAsync();
        try { await context.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException)
        { throw new RamshaErrorException((RamshaResultStatus)409, "The setting was changed by another request. Reload and retry."); }
        catch (DbUpdateException exception) when (IsUniqueConflict(exception.InnerException))
        { throw new RamshaErrorException((RamshaResultStatus)409, "A concurrent setting write conflicted. Reload and retry."); }
    }

    private static bool IsUniqueConflict(Exception? error)
    {
        if (error is not DbException) return false;
        var type = error.GetType();
        return type.GetProperty("SqlState")?.GetValue(error) as string == "23505"
            || type.GetProperty("Number")?.GetValue(error) is int number && number is 2601 or 2627
            || type.GetProperty("SqliteExtendedErrorCode")?.GetValue(error) is int code && code is 1555 or 2067;
    }
}
