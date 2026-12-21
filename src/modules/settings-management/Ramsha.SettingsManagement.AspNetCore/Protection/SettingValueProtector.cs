using Microsoft.AspNetCore.DataProtection;
using Ramsha.SettingsManagement.Domain;

namespace Ramsha.SettingsManagement.AspNetCore;

/// <summary>
/// Protects encrypted setting values using ASP.NET Core Data Protection.
/// </summary>
// Uses Ramsha.AspNetCore's existing Data Protection dependency while NuGet access
// is blocked. TODO: Reassess standalone cryptography package integration when
// restore is available; keep this hosting adapter out of Domain, API and Persistence.
// Preserve the purpose/prefix/key-ring identity so existing secrets remain readable.
public class SettingValueProtector(IDataProtectionProvider provider) : ISettingValueProtector
{
    private const string Prefix = "ramsha-protected:v1:";

    private IDataProtector For(string name) => provider.CreateProtector("Ramsha.SettingsManagement.v1", name);

    /// <inheritdoc />
    public string Protect(string settingName, string value) => Prefix + For(settingName).Protect(value);

    /// <inheritdoc />
    public string Unprotect(string settingName, string value)
    {
        if (!value.StartsWith(Prefix, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Encrypted setting contains legacy plaintext. Migrate it before use.");
        }

        return For(settingName).Unprotect(value[Prefix.Length..]);
    }
}
