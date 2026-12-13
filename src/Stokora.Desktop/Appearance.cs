using System.Globalization;
using System.Text.Json;
using Stokora.Core;

namespace Stokora.Desktop;

internal sealed record Appearance(string Language = "ar", bool Dark = false)
{
    public static Appearance Current { get; private set; } = new();
    public static bool Arabic => Current.Language == "ar";
    public static readonly string[] Languages = ["ar", "en", "tr"];
    public static RightToLeft Direction => Arabic ? RightToLeft.Yes : RightToLeft.No;

    public static void Load(string folder)
    {
        Appearance? saved = null;
        try
        {
            var path = Path.Combine(folder, "appearance.json");
            if (File.Exists(path)) saved = JsonSerializer.Deserialize<Appearance>(File.ReadAllText(path));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        { Diagnostics.Write("preferences-read", ex); }
        Apply(saved is not null && Languages.Contains(saved.Language) ? saved : new());
    }

    private static void Apply(Appearance appearance)
    {
        Current = appearance;
        var culture = CultureInfo.GetCultureInfo(appearance.Language switch { "en" => "en-US", "tr" => "tr-TR", _ => "ar-EG" });
        CultureInfo.CurrentCulture = CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.CurrentUICulture = CultureInfo.DefaultThreadCurrentUICulture = culture;
    }

    public static void Save(string folder, Appearance appearance)
    {
        Directory.CreateDirectory(folder);
        var file = Path.Combine(folder, "appearance.json");
        var temp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(appearance));
            File.Move(temp, file, overwrite: true);
            Apply(appearance);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    public static Control Picker(string folder, Action redraw)
    {
        var row = Theme.Layout(2, 1);
        Theme.Columns(row, -53, -47);
        var language = EditDialog.Select(new[] { "العربية", "English", "Türkçe" });
        language.Name = "Language";
        language.AccessibleName = Words.Get("Dil");
        language.SelectedIndex = Array.IndexOf(Languages, Current.Language);
        var mode = EditDialog.Select(new[] { Words.Get("Gündüz"), Words.Get("Gece") });
        mode.Name = "Mode";
        mode.AccessibleName = Words.Get("Görünüm");
        mode.SelectedIndex = Current.Dark ? 1 : 0;
        foreach (var input in new[] { language, mode })
        {
            input.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            input.Margin = new Padding(3);
        }
        row.Controls.Add(language, 0, 0);
        row.Controls.Add(mode, 1, 0);
        language.SelectionChangeCommitted += (_, _) => Update(Current with { Language = Languages[language.SelectedIndex] });
        mode.SelectionChangeCommitted += (_, _) => Update(Current with { Dark = mode.SelectedIndex == 1 });
        void Update(Appearance next)
        {
            try { Save(folder, next); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Diagnostics.Write("preferences-save", error);
                MessageBox.Show(row, Words.Get("Tercihler kaydedilemedi."), "Stokora");
            }
            row.BeginInvoke(redraw);
        }
        return row;
    }
}
