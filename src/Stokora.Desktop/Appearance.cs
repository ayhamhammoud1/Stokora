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
        var row = Theme.Layout(3, 1);
        Theme.Columns(row, -54, -23, -23);
        var language = EditDialog.Select(new[] { "العربية", "English", "Türkçe" });
        language.Name = "Language";
        language.AccessibleName = Words.Get("Dil");
        language.SelectedIndex = Array.IndexOf(Languages, Current.Language);
        language.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        language.Margin = new Padding(3);
        row.Controls.Add(language, 0, 0);
        language.SelectionChangeCommitted += (_, _) => Update(Current with { Language = Languages[language.SelectedIndex] });
        foreach (var night in new[] { false, true })
        {
            var button = new ActionButton("", 36, night ? "moon" : "sun", Current.Dark == night ? "primary" : "secondary")
            {
                Name = night ? "Night" : "Day", AccessibleName = Words.Get(night ? "Gece" : "Gündüz"),
                Dock = DockStyle.Fill, Margin = new Padding(2, 5, 2, 5)
            };
            button.Click += (_, _) => Update(Current with { Dark = night }, button);
            row.Controls.Add(button, night ? 2 : 1, 0);
        }
        void Update(Appearance next, Control? trigger = null)
        {
            if (next == Current) return;
            using var wave = trigger is null ? null : ThemeWave.Capture(trigger);
            try { Save(folder, next); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Diagnostics.Write("preferences-save", error);
                MessageBox.Show(row, Words.Get("Tercihler kaydedilemedi."), "Stokora");
                return;
            }
            if (trigger is null) row.BeginInvoke(redraw);
            else
            {
                redraw();
                wave?.Reveal(next.Dark);
            }
        }
        return row;
    }
}
