using System.Globalization;
using System.Resources;

namespace Stokora.Core;

public static class Words
{
    private static readonly ResourceManager Resources = new("Stokora.Core.Resources.Strings", typeof(Words).Assembly);

    public static string Get(string key) => InLanguage(key, CultureInfo.CurrentUICulture);

    public static string InLanguage(string key, CultureInfo culture) => Resources.GetString(key, culture) ?? key;

    public static string Sample(string name)
    {
        var key = "Sample." + name;
        var translated = Get(key);
        return translated == key ? name : translated;
    }

    public static string Format(string key, params object?[] values) =>
        string.Format(CultureInfo.CurrentCulture, Get(key), values);
}
