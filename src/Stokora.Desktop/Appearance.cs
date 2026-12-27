using System.Globalization;
using System.Text.Json;
using Stokora.Core;
using Stokora.Desktop.Design;

namespace Stokora.Desktop;

internal sealed record Appearance(string Language = "ar", bool Dark = false)
{
    public static Appearance Current { get; private set; } = new();
    public static bool Arabic => Current.Language == "ar";
    public static readonly string[] Languages = ["ar", "en", "tr"];
    public static RightToLeft Direction => Arabic ? RightToLeft.Yes : RightToLeft.No;
    private static bool? _skinIsDark;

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
        EnsureSkin();
    }

    // Language changes do not require a global DevExpress skin update.
    internal static void EnsureSkin()
    {
        if (_skinIsDark == Current.Dark) return;
        DevExpress.LookAndFeel.UserLookAndFeel.Default.SetSkinStyle(
            "WXI", Current.Dark ? "Darkness" : "Clearness");
        _skinIsDark = Current.Dark;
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
        var language = EditDialog.Choices(new[] { "العربية", "English", "Türkçe" });
        language.Name = "Language";
        language.AccessibleName = Words.Get("Dil");
        language.SelectedIndex = Array.IndexOf(Languages, Current.Language);
        language.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        language.Margin = new Padding(3, 6, 3, 6);
        row.Controls.Add(language, 0, 0);
        language.SelectedIndexChanged += (_, _) =>
        {
            if (language.SelectedIndex >= 0 && language.SelectedIndex < Languages.Length)
                Update(row, folder, redraw, Current with { Language = Languages[language.SelectedIndex] });
        };
        foreach (var night in new[] { false, true })
        {
            var button = new ActionButton("", 36, night ? "moon" : "sun", Current.Dark == night ? "primary" : "secondary")
            {
                Name = night ? "Night" : "Day",
                AccessibleName = Words.Get(night ? "Gece" : "Gündüz"),
                Dock = DockStyle.Fill,
                Margin = new Padding(2, 5, 2, 5)
            };
            button.Click += (_, _) => Update(row, folder, redraw, Current with { Dark = night }, button);
            row.Controls.Add(button, night ? 2 : 1, 0);
        }
        return row;
    }

    public static Control CreateTopBarControls(string folder, Action redraw)
    {
        var bar = Theme.Layout(2, 1);
        bar.Margin = Padding.Empty;
        Theme.Columns(bar, 134, 82);

        // Tactile language segmented strip (ع | EN | TR)
        var langs = new Panel
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 11, 8, 11),
            BackColor = ThemeTokens.SurfaceSubtle
        };
        var langGrid = Theme.Layout(3, 1);
        Theme.Columns(langGrid, -34, -33, -33);
        (string Code, string ShortLabel, string FullName)[] langItems =
        [
            ("ar", "ع", "العربية"),
            ("tr", "TR", "Türkçe"),
            ("en", "EN", "English")
        ];
        for (var i = 0; i < langItems.Length; i++)
        {
            var item = langItems[i];
            var selected = Current.Language == item.Code;
            var btn = new ActionButton(item.ShortLabel, 38, kind: "seg")
            {
                Name = "Lang_" + item.Code,
                AccessibleName = item.FullName,
                Selected = selected,
                Dock = DockStyle.Fill,
                Height = 32,
                Margin = new Padding(2),
                Font = Typography.Get(9f, true)
            };
            btn.Click += (_, _) => Update(bar, folder, redraw, Current with { Language = item.Code });
            langGrid.Controls.Add(btn, i, 0);
        }
        langs.Controls.Add(langGrid);
        bar.Controls.Add(langs, 0, 0);

        // Day / Night Sun & Moon pill preserving ThemeWave circular sweep
        var modes = Theme.Layout(2, 1);
        modes.Margin = new Padding(0, 11, 0, 11);
        Theme.Columns(modes, -50, -50);
        foreach (var night in new[] { false, true })
        {
            var btn = new ActionButton("", 36, night ? "moon" : "sun", Current.Dark == night ? "primary" : "secondary")
            {
                Name = night ? "Night" : "Day",
                AccessibleName = Words.Get(night ? "Gece" : "Gündüz"),
                Dock = DockStyle.Fill,
                Height = 32,
                Margin = new Padding(2, 0, 2, 0)
            };
            btn.Click += (_, _) => Update(bar, folder, redraw, Current with { Dark = night }, btn);
            modes.Controls.Add(btn, night ? 1 : 0, 0);
        }
        bar.Controls.Add(modes, 1, 0);
        return bar;
    }

    private static void Update(Control host, string folder, Action redraw, Appearance next, Control? trigger = null)
    {
        if (host.IsDisposed || host.Disposing || next == Current) return;
        using var wave = trigger is null || !ThemeTokens.AnimationsEnabled ? null : ThemeWave.Capture(trigger);
        try { Save(folder, next); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Diagnostics.Write("preferences-save", error);
            DevExpress.XtraEditors.XtraMessageBox.Show(host, Words.Get("Tercihler kaydedilemedi."), "Stokora");
            return;
        }
        // A role or language change can recreate the toolbar before a queued click finishes.
        // Dispatch through the UI context, which survives that control's handle.
        if (trigger is null && SynchronizationContext.Current is WindowsFormsSynchronizationContext ui)
        {
            var owner = host.FindForm();
            ui.Post(_ => { if (owner is { IsDisposed: false, Disposing: false }) redraw(); }, null);
        }
        else
        {
            redraw();
            wave?.Reveal(next.Dark);
        }
    }
}
