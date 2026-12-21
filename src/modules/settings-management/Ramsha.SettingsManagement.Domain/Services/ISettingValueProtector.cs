namespace Ramsha.SettingsManagement.Domain;

/// <summary>
/// Infrastructure supplies protection; domain settings logic never depends on a specific cryptography framework.
/// </summary>
public interface ISettingValueProtector
{
    /// <summary>Encrypts or protects a plaintext setting value.</summary>
    string Protect(string settingName, string value);

    /// <summary>Decrypts or unprotects a stored protected setting value.</summary>
    string Unprotect(string settingName, string value);
}
