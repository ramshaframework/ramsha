using Ramsha.Security.Claims;
using Ramsha.SettingsManagement.Contracts;
using Ramsha.SettingsManagement.Shared;

namespace Ramsha.SettingsManagement.Application;

/// <summary>
/// Delegates settings target discovery to the registered <see cref="ISettingManagementTargetProvider"/> for a provider scope.
/// </summary>
public sealed class SettingManagementTargetService(
    IPrincipalAccessor principal,
    IEnumerable<ISettingManagementTargetProvider> providers) : ISettingManagementTargetService
{
    /// <inheritdoc />
    public Task<IReadOnlyList<SettingTargetOptionDto>> GetTargetsAsync(
        string providerName,
        SettingManagementTargetQuery query,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (principal.Principal?.Identities.Any(x => x.IsAuthenticated) != true)
        {
            throw new RamshaErrorException(RamshaResultStatus.Unauthenticated)
                .WithLocalizedMessage<RamshaSettingsManagementResource>(SettingsManagementMessageKeys.AuthenticationIsRequired);
        }

        if (query.Operation is not (SettingManagementOperation.Read or SettingManagementOperation.Write or SettingManagementOperation.Reset))
        {
            throw new RamshaErrorException(RamshaResultStatus.Invalid)
                .WithLocalizedMessage<RamshaSettingsManagementResource>(SettingsManagementMessageKeys.InvalidSettingsProviderScope);
        }

        var matches = providers.Where(x => x.ProviderName == providerName).ToArray();
        if (matches.Length > 1)
        {
            throw new InvalidOperationException("Duplicate setting management target provider.");
        }

        // No Organization dependency or artificial feature flags: only registered integrations expose targets.
        return matches.Length == 0
            ? Task.FromResult<IReadOnlyList<SettingTargetOptionDto>>([])
            : matches[0].GetTargetsAsync(query, cancellationToken);
    }
}
