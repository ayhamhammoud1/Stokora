using System.Runtime.InteropServices;

namespace Stokora.Desktop.Design;

/// <summary>
/// Centralized Day (soft luminous) and Night (deep royal indigo) palette tokens and spacing constants.
/// Shared across WinForms views and ready to map into DevExpress Skins later.
/// </summary>
internal static class ThemeTokens
{
    public const int SidebarExpandedWidth = 236;
    public const int SidebarCollapsedWidth = 70;
    public const float RadiusSm = 8f;
    public const float RadiusMd = 12f;
    public const float RadiusLg = 16f;

    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
    private static extern bool SystemParametersInfo(uint action, uint param, out int value, uint flags);

    public static bool LightweightMode { get; private set; }

    public static void Configure(bool lightweight) => LightweightMode = lightweight;

    public static bool AnimationsEnabled
    {
        get
        {
            if (LightweightMode || SystemInformation.HighContrast) return false;
            const uint ClientAreaAnimation = 0x1042;
            return !SystemParametersInfo(ClientAreaAnimation, 0, out var enabled, 0) || enabled != 0;
        }
    }

    // Named colors such as Color.White are not palette values. Each surface
    // uses a distinct pair so repeated day/night changes are reversible.
    private static readonly Dictionary<Color, Color> ToDark = new();
    private static readonly Dictionary<Color, Color> ToLight = new();

    private readonly record struct Tone(Color Light, Color Dark)
    {
        public Color Value => Appearance.Current.Dark ? Dark : Light;
    }

    private static Tone Pair(int light, int dark)
    {
        var day = Color.FromArgb(unchecked((int)0xff000000) | light);
        var night = Color.FromArgb(unchecked((int)0xff000000) | dark);
        ToDark.Add(day, night);
        ToLight.Add(night, day);
        return new(day, night);
    }

    internal static Color Resolve(Color color) =>
        (Appearance.Current.Dark ? ToDark : ToLight).GetValueOrDefault(color, color);

    // App surfaces (Design A light + Design B deep indigo)
    private static readonly Tone CanvasTone = Pair(0xF4F6FB, 0x090D1E);
    public static Color Canvas => CanvasTone.Value;
    private static readonly Tone SurfaceTone = Pair(0xFFFFFF, 0x121933);
    public static Color Surface => SurfaceTone.Value;
    private static readonly Tone SurfaceElevatedTone = Pair(0xFEFEFF, 0x192244);
    public static Color SurfaceElevated => SurfaceElevatedTone.Value;
    private static readonly Tone SurfaceSubtleTone = Pair(0xF1F5F9, 0x171F3D);
    public static Color SurfaceSubtle => SurfaceSubtleTone.Value;

    // Sidebar surfaces (dark indigo in night, deep slate-indigo or crisp dark in day — harmonized across modes)
    private static readonly Tone SidebarBgTone = Pair(0x191936, 0x10132B);
    public static Color SidebarBg => SidebarBgTone.Value;
    private static readonly Tone SidebarHoverTone = Pair(0x232C4E, 0x1B2344);
    public static Color SidebarHover => SidebarHoverTone.Value;
    private static readonly Tone SidebarActiveTone = Pair(0x5846BA, 0x5541B4);
    public static Color SidebarActive => SidebarActiveTone.Value;
    private static readonly Tone SidebarBorderTone = Pair(0x252E52, 0x1F284A);
    public static Color SidebarBorder => SidebarBorderTone.Value;
    public static Color SidebarText => Color.FromArgb(248, 250, 252);
    public static Color SidebarMuted => Color.FromArgb(170, 182, 214);

    // Borders
    private static readonly Tone BorderTone = Pair(0xE2E8F0, 0x283359);
    public static Color Border => BorderTone.Value;
    private static readonly Tone BorderAccentTone = Pair(0xC4B5FD, 0x6E56CF);
    public static Color BorderAccent => BorderAccentTone.Value;

    // Typography inks
    private static readonly Tone TextPrimaryTone = Pair(0x0F172A, 0xF8FAFC);
    public static Color TextPrimary => TextPrimaryTone.Value;
    private static readonly Tone TextMutedTone = Pair(0x475569, 0x94A3B8);
    public static Color TextMuted => TextMutedTone.Value;
    private static readonly Tone TextSoftTone = Pair(0x64748B, 0x7384A3);
    public static Color TextSoft => TextSoftTone.Value;

    // Brand & semantic colors
    private static readonly Tone AccentTone = Pair(0x5B43C2, 0x9F8DFB);
    public static Color Accent => AccentTone.Value;
    public static Color AccentSolid => Color.FromArgb(110, 86, 207);
    public static Color AccentHover => Color.FromArgb(91, 67, 194);
    private static readonly Tone AccentSoftTone = Pair(0xEDE9FE, 0x251F4D);
    public static Color AccentSoft => AccentSoftTone.Value;

    private static readonly Tone EmeraldTone = Pair(0x059669, 0x34D399);
    public static Color Emerald => EmeraldTone.Value;
    public static Color EmeraldSolid => Color.FromArgb(16, 185, 129);
    private static readonly Tone EmeraldSoftTone = Pair(0xD1FAE5, 0x11362E);
    public static Color EmeraldSoft => EmeraldSoftTone.Value;

    private static readonly Tone AmberTone = Pair(0xB45309, 0xFBBF24);
    public static Color Amber => AmberTone.Value;
    private static readonly Tone AmberSoftTone = Pair(0xFEF3C7, 0x3B2B14);
    public static Color AmberSoft => AmberSoftTone.Value;

    private static readonly Tone RoseTone = Pair(0xBE123C, 0xFB7185);
    public static Color Rose => RoseTone.Value;
    private static readonly Tone RoseSoftTone = Pair(0xFFE4E6, 0x3D1A2B);
    public static Color RoseSoft => RoseSoftTone.Value;

    private static readonly Tone CyanTone = Pair(0x0284C7, 0x22D3EE);
    public static Color Cyan => CyanTone.Value;
    private static readonly Tone CyanSoftTone = Pair(0xE0F2FE, 0x132E47);
    public static Color CyanSoft => CyanSoftTone.Value;
}
