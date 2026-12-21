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

    private static Color Tone(int light, int dark) =>
        Color.FromArgb(unchecked((int)0xFF000000) | (Appearance.Current.Dark ? dark : light));

    // App surfaces (Design A light + Design B deep indigo)
    public static Color Canvas => Tone(0xF4F6FB, 0x090D1E);
    public static Color Surface => Tone(0xFFFFFF, 0x121933);
    public static Color SurfaceElevated => Tone(0xFFFFFF, 0x192244);
    public static Color SurfaceSubtle => Tone(0xF1F5F9, 0x171F3D);

    // Sidebar surfaces (dark indigo in night, deep slate-indigo or crisp dark in day — harmonized across modes)
    public static Color SidebarBg => Tone(0x191936, 0x10132B);
    public static Color SidebarHover => Tone(0x232C4E, 0x1B2344);
    public static Color SidebarActive => Tone(0x5846BA, 0x5541B4);
    public static Color SidebarBorder => Tone(0x252E52, 0x1F284A);
    public static Color SidebarText => Color.FromArgb(248, 250, 252);
    public static Color SidebarMuted => Color.FromArgb(170, 182, 214);

    // Borders
    public static Color Border => Tone(0xE2E8F0, 0x283359);
    public static Color BorderAccent => Tone(0xC4B5FD, 0x6E56CF);

    // Typography inks
    public static Color TextPrimary => Tone(0x0F172A, 0xF8FAFC);
    public static Color TextMuted => Tone(0x475569, 0x94A3B8);
    public static Color TextSoft => Tone(0x64748B, 0x7384A3);

    // Brand & semantic colors
    public static Color Accent => Tone(0x5B43C2, 0x9F8DFB);
    public static Color AccentSolid => Color.FromArgb(110, 86, 207);
    public static Color AccentHover => Color.FromArgb(91, 67, 194);
    public static Color AccentSoft => Tone(0xEDE9FE, 0x251F4D);

    public static Color Emerald => Tone(0x059669, 0x34D399);
    public static Color EmeraldSolid => Color.FromArgb(16, 185, 129);
    public static Color EmeraldSoft => Tone(0xD1FAE5, 0x11362E);

    public static Color Amber => Tone(0xB45309, 0xFBBF24);
    public static Color AmberSoft => Tone(0xFEF3C7, 0x3B2B14);

    public static Color Rose => Tone(0xBE123C, 0xFB7185);
    public static Color RoseSoft => Tone(0xFFE4E6, 0x3D1A2B);

    public static Color Cyan => Tone(0x0284C7, 0x22D3EE);
    public static Color CyanSoft => Tone(0xE0F2FE, 0x132E47);
}
