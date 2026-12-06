using Microsoft.AspNetCore.DataProtection;
using Ramsha.SettingsManagement.Domain;

namespace Ramsha.SettingsManagement.Api;

// TODO: Temporary API placement while NuGet access is blocked. Once the standalone
// cryptography package can be restored, move this adapter and its registration to
// an appropriate infrastructure layer. Keep ISettingValueProtector in Domain,
// and preserve the purpose/prefix/key-ring identity so existing secrets remain readable.
public class SettingValueProtector(IDataProtectionProvider provider) : ISettingValueProtector
{
    private const string Prefix = "ramsha-protected:v1:";
    private IDataProtector For(string name) => provider.CreateProtector("Ramsha.SettingsManagement.v1", name);
    public string Protect(string settingName, string value) => Prefix + For(settingName).Protect(value);
    public string Unprotect(string settingName, string value)
    {
        if (!value.StartsWith(Prefix, StringComparison.Ordinal))
            throw new InvalidOperationException("Encrypted setting contains legacy plaintext. Migrate it before use.");
        return For(settingName).Unprotect(value[Prefix.Length..]);
    }
}
