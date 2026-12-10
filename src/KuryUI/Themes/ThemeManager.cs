using System.Windows;
using System.Windows.Media;
using KuryUI.Core;
using Microsoft.Win32;

namespace KuryUI.Themes;

/// <summary>
/// Owns the color palette and Liquid Glass brushes. Every control binds with DynamicResource so switching
/// light/dark/liquid-glass/accent at runtime updates the whole UI instantly.
/// </summary>
public static class ThemeManager
{
    public static bool IsDark { get; private set; }
    public static bool IsLiquidGlass => string.Equals(SettingsStore.Current.Theme, "Liquid Glass", StringComparison.OrdinalIgnoreCase);
    public static Color Accent { get; private set; } = Color.FromRgb(0x0A, 0x84, 0xFF);

    // Tints laid over the acrylic blur (alpha = how much of the color covers the blurred background).
    public static Color BarTint => IsLiquidGlass
        ? (IsDark ? Color.FromArgb(0x32, 0x14, 0x16, 0x1E) : Color.FromArgb(0x2C, 0xF8, 0xFA, 0xFF))
        : (IsDark ? Color.FromArgb(0x70, 0x1A, 0x1A, 0x1C) : Color.FromArgb(0x60, 0xF2, 0xF2, 0xF5));

    /// <summary>
    /// Tint for frosted windows that hold a lot of text (Settings, About This PC, the welcome tour).
    /// </summary>
    public static Color ReadableGlassTint => IsLiquidGlass
        ? (IsDark ? Color.FromArgb(0x46, 0x18, 0x1A, 0x22) : Color.FromArgb(0x42, 0xF8, 0xF9, 0xFC))
        : (IsDark ? Color.FromArgb(0x58, 0x22, 0x22, 0x26) : Color.FromArgb(0x48, 0xF7, 0xF7, 0xF9));

    public static Color PopupTint => IsLiquidGlass
        ? (IsDark ? Color.FromArgb(0x36, 0x18, 0x1B, 0x24) : Color.FromArgb(0x32, 0xF9, 0xFA, 0xFF))
        : (IsDark ? Color.FromArgb(0x58, 0x22, 0x22, 0x26) : Color.FromArgb(0x58, 0xF6, 0xF6, 0xF8));

    public static Color DockTint => IsLiquidGlass
        ? (IsDark ? Color.FromArgb(0x34, 0x14, 0x17, 0x20) : Color.FromArgb(0x28, 0xFA, 0xFC, 0xFF))
        : (IsDark ? Color.FromArgb(0xA8, 0x10, 0x10, 0x16) : Color.FromArgb(0x92, 0xF3, 0xF4, 0xF8));

    public static Color FullscreenTint => IsDark ? Color.FromArgb(0x58, 0x10, 0x10, 0x16) : Color.FromArgb(0x48, 0x20, 0x22, 0x2A);

    public static Color PopupBorderColor => IsLiquidGlass
        ? (IsDark ? Color.FromRgb(0x7C, 0x82, 0x90) : Color.FromRgb(0xEA, 0xED, 0xF2))
        : (IsDark ? Color.FromRgb(0x55, 0x55, 0x5A) : Color.FromRgb(0xC4, 0xC4, 0xC8));

    public static event Action ThemeChanged;

    private static readonly Dictionary<string, Color> AccentPresets = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Blue"] = Color.FromRgb(0x0A, 0x84, 0xFF),
        ["Purple"] = Color.FromRgb(0xA0, 0x5A, 0xE0),
        ["Pink"] = Color.FromRgb(0xF0, 0x4F, 0x9A),
        ["Red"] = Color.FromRgb(0xF0, 0x44, 0x3A),
        ["Orange"] = Color.FromRgb(0xF7, 0x82, 0x1B),
        ["Yellow"] = Color.FromRgb(0xF5, 0xB4, 0x00),
        ["Green"] = Color.FromRgb(0x34, 0xB8, 0x4A),
        ["Graphite"] = Color.FromRgb(0x8C, 0x8C, 0x8C),
    };

    public static IEnumerable<string> AccentNames => new[] { "System" }.Concat(AccentPresets.Keys);

    /// <summary>The named accent colors (for color pickers).</summary>
    public static IReadOnlyList<(string Name, Color Color)> AccentChoices =>
        AccentPresets.Select(p => (p.Key, p.Value)).ToList();

    public static void Initialize()
    {
        SystemEvents.UserPreferenceChanged += (_, e) =>
        {
            if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.Color or UserPreferenceCategory.VisualStyle)
                Application.Current?.Dispatcher.BeginInvoke(Apply);
        };
        Apply();
    }

    public static void Apply()
    {
        var s = SettingsStore.Current;
        IsDark = s.Theme switch
        {
            "Dark" => true,
            "Light" => false,
            _ => SystemStatus.IsSystemDark(),
        };
        bool liquid = IsLiquidGlass;
        Accent = AccentPresets.TryGetValue(s.Accent ?? "", out var c) ? c : SystemStatus.GetSystemAccent() ?? AccentPresets["Blue"];

        bool blur = Native.Backdrop.BlurAvailable;
        var r = Application.Current.Resources;

        Color text = IsDark ? Color.FromRgb(0xF5, 0xF5, 0xF7) : Color.FromRgb(0x1D, 0x1D, 0x1F);
        Color secondary = IsDark ? Color.FromArgb(0x99, 0xEB, 0xEB, 0xF5) : Color.FromArgb(0x8C, 0x3C, 0x3C, 0x43);

        Set(r, "Brush.Text", text);
        Set(r, "Brush.SecondaryText", secondary);
        Set(r, "Brush.Accent", Accent);
        Set(r, "Brush.AccentText", Colors.White);

        // Glass surfaces: the blur + tint come from DWM, WPF only adds a whisper of color.
        Set(r, "Brush.BarGlass", Color.FromArgb(0x00, 0, 0, 0));
        Set(r, "Brush.PopupGlass", Color.FromArgb(0x00, 0, 0, 0));
        Set(r, "Brush.FullscreenGlass", Color.FromArgb(0x00, 0, 0, 0));
        // Fallback surfaces (no blur available): see-through, not opaque.
        Set(r, "Brush.BarBackground", IsDark ? Color.FromArgb(liquid ? (byte)0xA4 : (byte)0xC8, 0x1C, 0x1C, 0x1E) : Color.FromArgb(liquid ? (byte)0x9C : (byte)0xC0, 0xF2, 0xF2, 0xF4));
        Set(r, "Brush.PopupBackground", IsDark ? Color.FromArgb(liquid ? (byte)0xC4 : (byte)0xE6, 0x26, 0x26, 0x29) : Color.FromArgb(liquid ? (byte)0xC2 : (byte)0xE6, 0xF5, 0xF5, 0xF7));
        Set(r, "Brush.FullscreenBackground", Color.FromArgb(0xC8, 0x14, 0x14, 0x1A));
        // Context menus have no blur, keep them nearly opaque.
        Set(r, "Brush.Menu", IsDark ? Color.FromArgb(0xF5, 0x2B, 0x2B, 0x2D) : Color.FromArgb(0xF7, 0xF7, 0xF7, 0xF7));
        Set(r, "Brush.PopupBorder", IsDark ? Color.FromArgb(liquid ? (byte)0x78 : (byte)0x50, 0xFF, 0xFF, 0xFF) : Color.FromArgb(liquid ? (byte)0x78 : (byte)0x30, liquid ? (byte)0xFF : (byte)0x00, liquid ? (byte)0xFF : (byte)0x00, liquid ? (byte)0xFF : (byte)0x00));
        Set(r, "Brush.Separator", IsDark ? Color.FromArgb(liquid ? (byte)0x38 : (byte)0x30, 0xFF, 0xFF, 0xFF) : Color.FromArgb(liquid ? (byte)0x28 : (byte)0x22, 0x00, 0x00, 0x00));
        Set(r, "Brush.Hover", IsDark ? Color.FromArgb(0x2A, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x1C, 0x00, 0x00, 0x00));
        Set(r, "Brush.Pressed", IsDark ? Color.FromArgb(0x40, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x2C, 0x00, 0x00, 0x00));
        Set(r, "Brush.Field", IsDark ? Color.FromArgb(0x26, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x14, 0x00, 0x00, 0x00));
        Set(r, "Brush.Track", IsDark ? Color.FromArgb(0x40, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x26, 0x00, 0x00, 0x00));
        Set(r, "Brush.SliderTrack", IsDark ? Color.FromArgb(liquid ? (byte)0x32 : (byte)0x38, 0xFF, 0xFF, 0xFF) : Color.FromArgb(liquid ? (byte)0x30 : (byte)0x1F, liquid ? (byte)0xFF : (byte)0x00, liquid ? (byte)0xFF : (byte)0x00, liquid ? (byte)0xFF : (byte)0x00));
        Set(r, "Brush.SliderEdge", IsDark ? Color.FromArgb(liquid ? (byte)0x5C : (byte)0x1A, 0xFF, 0xFF, 0xFF) : Color.FromArgb(liquid ? (byte)0x90 : (byte)0x14, liquid ? (byte)0xFF : (byte)0x00, liquid ? (byte)0xFF : (byte)0x00, liquid ? (byte)0xFF : (byte)0x00));
        Set(r, "Brush.Window", IsDark ? Color.FromRgb(0x1E, 0x1E, 0x20) : Color.FromRgb(0xF2, 0xF2, 0xF4));
        Set(r, "Brush.Card", IsDark ? Color.FromRgb(0x2A, 0x2A, 0x2D) : Colors.White);
        Set(r, "Brush.Sidebar", IsDark ? Color.FromRgb(0x26, 0x26, 0x28) : Color.FromRgb(0xE8, 0xE8, 0xEB));
        Set(r, "Brush.DockIndicator", IsDark ? Color.FromArgb(0xC8, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0xA0, 0x00, 0x00, 0x00));
        Set(r, "Brush.Tooltip", IsDark ? Color.FromArgb(liquid ? (byte)0xDC : (byte)0xF0, 0x3A, 0x3A, 0x3C) : Color.FromArgb(liquid ? (byte)0xDC : (byte)0xF0, 0xEC, 0xEC, 0xEC));

        if (liquid)
        {
            // Liquid Glass: translucent gradient fills, diagonal specular edge rims, glossy highlights.
            SetGradient(r, "Brush.GlassCard",
                IsDark ? Color.FromArgb(0x24, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x52, 0xFF, 0xFF, 0xFF),
                IsDark ? Color.FromArgb(0x10, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x26, 0xFF, 0xFF, 0xFF));

            if (blur)
            {
                SetGradient(r, "Brush.DockPlate",
                    IsDark ? Color.FromArgb(0x2C, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x46, 0xFF, 0xFF, 0xFF),
                    IsDark ? Color.FromArgb(0x0E, 0x18, 0x1C, 0x28) : Color.FromArgb(0x18, 0xFF, 0xFF, 0xFF),
                    IsDark ? Color.FromArgb(0x20, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x32, 0xFF, 0xFF, 0xFF));
            }
            else
            {
                SetGradient(r, "Brush.DockPlate",
                    IsDark ? Color.FromArgb(0xB8, 0x28, 0x2B, 0x36) : Color.FromArgb(0xCA, 0xFA, 0xFB, 0xFF),
                    IsDark ? Color.FromArgb(0x9E, 0x16, 0x18, 0x20) : Color.FromArgb(0xB0, 0xE6, 0xE9, 0xF2));
            }

            SetSpecularBorder(r, "Brush.DockBorder",
                IsDark ? Color.FromArgb(0xC2, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0xEC, 0xFF, 0xFF, 0xFF),
                IsDark ? Color.FromArgb(0x2E, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x52, 0xFF, 0xFF, 0xFF),
                IsDark ? Color.FromArgb(0x78, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0xB4, 0xFF, 0xFF, 0xFF));

            SetGradient(r, "Brush.DockGloss",
                IsDark ? Color.FromArgb(0x3E, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x5E, 0xFF, 0xFF, 0xFF),
                Color.FromArgb(0x00, 0xFF, 0xFF, 0xFF));

            Set(r, "Brush.DockHover", IsDark ? Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x52, 0xFF, 0xFF, 0xFF));

            // Action & Control Center buttons
            SetGradient(r, "Brush.ControlBg",
                IsDark ? Color.FromArgb(0x34, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x88, 0xFF, 0xFF, 0xFF),
                IsDark ? Color.FromArgb(0x18, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x50, 0xFF, 0xFF, 0xFF));
            SetGradient(r, "Brush.ControlHover",
                IsDark ? Color.FromArgb(0x50, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0xB4, 0xFF, 0xFF, 0xFF),
                IsDark ? Color.FromArgb(0x28, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x78, 0xFF, 0xFF, 0xFF));
            SetGradient(r, "Brush.ControlPressed",
                IsDark ? Color.FromArgb(0x22, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x54, 0xFF, 0xFF, 0xFF),
                IsDark ? Color.FromArgb(0x14, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x38, 0xFF, 0xFF, 0xFF));
            SetSpecularBorder(r, "Brush.ControlBorder",
                IsDark ? Color.FromArgb(0x9C, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0xDF, 0xFF, 0xFF, 0xFF),
                IsDark ? Color.FromArgb(0x28, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x4C, 0xFF, 0xFF, 0xFF),
                IsDark ? Color.FromArgb(0x64, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0xA0, 0xFF, 0xFF, 0xFF));
            SetGradient(r, "Brush.ControlGloss",
                IsDark ? Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x55, 0xFF, 0xFF, 0xFF),
                Color.FromArgb(0x00, 0xFF, 0xFF, 0xFF));
            SetGradient(r, "Brush.AccentGlass",
                Blend(Accent, Colors.White, 0.24),
                Accent,
                Blend(Accent, Colors.Black, 0.12));

            SetGradient(r, "Brush.Tile",
                IsDark ? Color.FromArgb(0x34, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x8E, 0xFF, 0xFF, 0xFF),
                IsDark ? Color.FromArgb(0x16, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x52, 0xFF, 0xFF, 0xFF));
            SetSpecularBorder(r, "Brush.TileBorder",
                IsDark ? Color.FromArgb(0x94, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0xD8, 0xFF, 0xFF, 0xFF),
                IsDark ? Color.FromArgb(0x26, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x44, 0xFF, 0xFF, 0xFF),
                IsDark ? Color.FromArgb(0x5E, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x98, 0xFF, 0xFF, 0xFF));
            SetGradient(r, "Brush.TileActive",
                Color.FromArgb(0xE8, 0xFF, 0xFF, 0xFF),
                Color.FromArgb(0xB4, 0xF5, 0xF7, 0xFF));
            Set(r, "Brush.TileIcon", IsDark ? Color.FromArgb(0x48, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x32, 0x00, 0x00, 0x00));

            Set(r, "Brush.BarButtonHover", IsDark ? Color.FromArgb(0x32, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x54, 0xFF, 0xFF, 0xFF));
            Set(r, "Brush.BarButtonOpen", IsDark ? Color.FromArgb(0x48, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x72, 0xFF, 0xFF, 0xFF));
            Set(r, "Brush.BarButtonBorder", IsDark ? Color.FromArgb(0x64, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x98, 0xFF, 0xFF, 0xFF));
        }
        else
        {
            // Classic KuryUI flat frosted look
            Set(r, "Brush.GlassCard", IsDark ? Color.FromArgb(0x16, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x14, 0x00, 0x00, 0x00));
            Set(r, "Brush.DockPlate", blur
                ? (IsDark ? Color.FromArgb(0x0E, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x26, 0xFF, 0xFF, 0xFF))
                : (IsDark ? Color.FromArgb(0xD2, 0x1B, 0x1B, 0x21) : Color.FromArgb(0xDA, 0xF1, 0xF2, 0xF6)));
            Set(r, "Brush.DockBorder", IsDark ? Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0xC4, 0xFF, 0xFF, 0xFF));
            Set(r, "Brush.DockGloss", Colors.Transparent);
            Set(r, "Brush.DockHover", Colors.Transparent);

            Color field = IsDark ? Color.FromArgb(0x26, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x14, 0x00, 0x00, 0x00);
            Color hover = IsDark ? Color.FromArgb(0x2A, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x1C, 0x00, 0x00, 0x00);
            Color pressed = IsDark ? Color.FromArgb(0x40, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x2C, 0x00, 0x00, 0x00);
            Set(r, "Brush.ControlBg", field);
            Set(r, "Brush.ControlHover", hover);
            Set(r, "Brush.ControlPressed", pressed);
            Set(r, "Brush.ControlBorder", Colors.Transparent);
            Set(r, "Brush.ControlGloss", Colors.Transparent);
            Set(r, "Brush.AccentGlass", Accent);

            Set(r, "Brush.Tile", IsDark ? Color.FromArgb(0x33, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x99, 0xFF, 0xFF, 0xFF));
            Set(r, "Brush.TileBorder", IsDark ? Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x22, 0x00, 0x00, 0x00));
            Set(r, "Brush.TileActive", Colors.White);
            Set(r, "Brush.TileIcon", IsDark ? Color.FromArgb(0x40, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x24, 0x00, 0x00, 0x00));

            Set(r, "Brush.BarButtonHover", hover);
            Set(r, "Brush.BarButtonOpen", pressed);
            Set(r, "Brush.BarButtonBorder", Colors.Transparent);
        }

        // The Dock plate when the user picked a corner radius: KuryUI draws the glass itself, because Windows' blur cannot take that
        // shape. The same light tint the Settings window has over its blur, with a faint sheen from the top, so it reads as glass.
        var glass = new LinearGradientBrush(
            IsDark ? Color.FromArgb(0xA0, 0x34, 0x34, 0x3C) : Color.FromArgb(0xB4, 0xFC, 0xFC, 0xFE),
            IsDark ? Color.FromArgb(0xA8, 0x1E, 0x1E, 0x24) : Color.FromArgb(0xA8, 0xEC, 0xED, 0xF3),
            new Point(0.5, 0), new Point(0.5, 1));
        glass.Freeze();
        r["Brush.DockPlateGlass"] = glass;

        ThemeChanged?.Invoke();
    }

    private static Color Blend(Color a, Color b, double t) => Color.FromArgb(
        (byte)(a.A + (b.A - a.A) * t),
        (byte)(a.R + (b.R - a.R) * t),
        (byte)(a.G + (b.G - a.G) * t),
        (byte)(a.B + (b.B - a.B) * t));

    private static void Set(ResourceDictionary r, string key, Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        r[key] = b;
    }

    private static void SetGradient(ResourceDictionary r, string key, Color top, Color bottom)
    {
        var g = new LinearGradientBrush(top, bottom, new Point(0, 0), new Point(0, 1));
        g.Freeze();
        r[key] = g;
    }

    private static void SetGradient(ResourceDictionary r, string key, Color top, Color mid, Color bottom)
    {
        var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
        g.GradientStops.Add(new GradientStop(top, 0.0));
        g.GradientStops.Add(new GradientStop(mid, 0.48));
        g.GradientStops.Add(new GradientStop(bottom, 1.0));
        g.Freeze();
        r[key] = g;
    }

    private static void SetSpecularBorder(ResourceDictionary r, string key, Color topLeft, Color mid, Color bottomRight)
    {
        var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
        g.GradientStops.Add(new GradientStop(topLeft, 0.0));
        g.GradientStops.Add(new GradientStop(mid, 0.48));
        g.GradientStops.Add(new GradientStop(bottomRight, 1.0));
        g.Freeze();
        r[key] = g;
    }
}
