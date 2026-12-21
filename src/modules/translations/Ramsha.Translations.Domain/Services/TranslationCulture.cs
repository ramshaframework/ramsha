using System.Globalization;

namespace Ramsha.Translations.Domain;

internal static class TranslationCulture
{
    public static bool TryNormalize(string? culture, out string name)
    {
        name = string.Empty;
        if (string.IsNullOrWhiteSpace(culture))
        {
            return false;
        }

        try
        {
            name = CultureInfo.GetCultureInfo(culture).Name;
            return name.Length > 0;
        }
        catch (CultureNotFoundException)
        {
            return false;
        }
    }
}
