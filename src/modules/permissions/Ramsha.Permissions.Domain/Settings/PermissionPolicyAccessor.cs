using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Ramsha.Permissions.Shared;
using Ramsha.Settings;

namespace Ramsha.Permissions.Domain;

public sealed class PermissionPolicyAccessor(ISettingResolver settings, IOptions<PermissionPolicyOptions> limits)
    : IPermissionPolicyAccessor
{
    private readonly Lazy<Task<PermissionPolicySnapshot>> snapshot = new(() => ReadAsync(settings, limits.Value));
    public Task<PermissionPolicySnapshot> GetAsync() => snapshot.Value;

    private static async Task<PermissionPolicySnapshot> ReadAsync(ISettingResolver settings, PermissionPolicyOptions limits)
    {
        var defaults = PermissionSettingNames.Defaults(limits);
        var values = await settings.ResolveManyAsync(defaults.Keys);
        var effective = new Dictionary<string, bool>(StringComparer.Ordinal);
        foreach (var (name, upperLimit) in defaults)
        {
            if (!values.TryGetValue(name, out var value) || value is not bool enabled)
                throw new InvalidOperationException($"Missing or invalid permission policy setting '{name}'.");
            effective.Add(name, upperLimit && enabled);
        }
        var revision = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n",
            effective.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => $"{x.Key}={x.Value}")))));
        var providers = limits.EditableProviders.Where(p => effective[PermissionSettingNames.ProviderManagement(p)])
            .OrderBy(p => p, StringComparer.Ordinal).ToArray();
        return new(effective[PermissionSettingNames.RoleCompanyInheritance], effective[PermissionSettingNames.UserCompanyInheritance],
            effective[PermissionSettingNames.BranchOverrideManagement], effective[PermissionSettingNames.DirectUserGrantManagement],
            Array.AsReadOnly(providers), revision);
    }
}

public sealed class PermissionPolicySettingValidator(IOptions<PermissionPolicyOptions> limits) : ISettingValueValidator
{
    public Task ValidateAsync(SettingDefinition definition, object value, string providerName, string? providerKey)
    {
        var defaults = PermissionSettingNames.Defaults(limits.Value);
        if (!defaults.TryGetValue(definition.Name, out var upperLimit)) return Task.CompletedTask;
        if (providerName != "G" || !string.IsNullOrEmpty(providerKey) || value is not bool enabled || enabled && !upperLimit)
            throw new RamshaErrorException((RamshaResultStatus)400)
                .WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.InvalidPolicySetting);
        return Task.CompletedTask;
    }
}
