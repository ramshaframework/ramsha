using Microsoft.AspNetCore.DataProtection;

namespace Ramsha.SettingsManagement.Domain;

public interface ISettingValueProtector
{
    string Protect(string settingName, string value);
    string Unprotect(string settingName, string value);
}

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
