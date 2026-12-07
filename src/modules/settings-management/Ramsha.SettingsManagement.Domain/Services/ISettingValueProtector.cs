namespace Ramsha.SettingsManagement.Domain;

/// <summary>Infrastructure supplies protection; domain settings logic never depends on a specific cryptography framework.</summary>
public interface ISettingValueProtector
{
    string Protect(string settingName, string value);
    string Unprotect(string settingName, string value);
}
