using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.Fonts;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Nodes.Screens.Settings;

// Keep each control’s spacing on the font that actually draws Ukrainian. The same source goes into both mods, each for its own language only:
// UkrainianLanguage.dll ("ukr") and UkrainianFont.dll (REPLACE: "rus" with Ukrainian texts put in its place).
// Three looks, picked in the launcher (user://launcher-ukrainian.json, "font"): "vatra" (or empty) draws Vatra Slab instead of Kreon as it is;
// "vatra2", also without any choice, looks as Vatra Slab does in the launcher: its own files (fonts/v2.py) with steps that match the size at which the game draws the letters,
// none of the fixed pixels that the game's themes add after every letter, and bold card titles.
// v3 uses calibrated advances for card titles and descriptions, fractional positioning and a denser distance field.
#if REPLACE
namespace UkrainianFont;

[ModInitializer("Start")]
public static class Mod
{
    public static void Start()
    {
        try { if (Ukrainian(ProjectSettings.GlobalizePath("user://localization_override/rus/settings_ui.json"))) new Harmony("UkrainianFont").PatchAll(typeof(Mod).Assembly); }
        catch (Exception e) { GD.PrintErr("UkrainianFont: " + e.Message); }
    }
    /// <summary>Real Russian must keep its look and its name.</summary>
    public static bool Ukrainian(string file)
    {
        if (!File.Exists(file)) return false; var s = File.ReadAllText(file);
        return s.IndexOfAny("іїєґІЇЄҐ".ToCharArray()) >= 0 && s.IndexOfAny("ыэъёЫЭЪЁ".ToCharArray()) < 0;
    }
}
#else
namespace UkrainianLanguage;
#endif

[HarmonyPatch(typeof(FontControlUtils), nameof(FontControlUtils.ApplyLocaleFontSubstitution))]
static class Fonts
{
#if REPLACE
    const string Lang = "rus";
#else
    const string Lang = "ukr";
#endif
    static readonly Dictionary<(Font, FontType, bool, bool), Font> Made = new();
    static readonly Dictionary<bool, FontFile> Loaded = new();
    static bool _reported;
    static readonly string Choice = Picked();
    static readonly bool LauncherMetrics = Choice == "vatra3";
    static readonly bool Tight = Choice is not ("vatra" or "");

    static string Picked()
    {
        try
        {
            var file = ProjectSettings.GlobalizePath("user://launcher-ukrainian.json"); if (!File.Exists(file)) return null;
            using var json = System.Text.Json.JsonDocument.Parse(File.ReadAllText(file));
            return json.RootElement.TryGetProperty("font", out var font) ? font.GetString() : null;
        }
        catch (Exception) { return null; }
    }

    internal static byte[] Data(bool bold)
    {
        using var s = typeof(Fonts).Assembly.GetManifestResourceStream((LauncherMetrics ? "vatra3-" : Tight ? "vatra2-" : "vatra-") + (bold ? "bold" : "regular")); var b = new byte[s.Length]; s.ReadExactly(b); return b;
    }
    static FontFile Slab(bool bold)
    {
        if (Loaded.TryGetValue(bold, out var f)) return f;
        var like = ResourceLoader.Load<FontFile>(bold ? "res://fonts/kreon_bold.ttf" : "res://fonts/kreon_regular.ttf"); // drawn in the same way as the game's own
        var result = new FontFile
        {
            Data = Data(bold), Antialiasing = like.Antialiasing, Hinting = like.Hinting, GenerateMipmaps = like.GenerateMipmaps,
            MultichannelSignedDistanceField = like.MultichannelSignedDistanceField, MsdfSize = like.MsdfSize, MsdfPixelRange = like.MsdfPixelRange
        };
        if (LauncherMetrics)
        {
            result.KeepRoundingRemainders = true;
            result.MsdfSize = 96;
            result.MsdfPixelRange = 48;
        }
        return Loaded[bold] = result;
    }
    // Shared themes can nest FontVariations. Preserve each layer without editing
    // any resource that a different language or control may still be using.
    static Font WithFace(Font original, Font face)
    {
        if (original is not FontVariation layer || layer.BaseFont == null) return face;
        var copy = (FontVariation)layer.Duplicate();
        copy.BaseFont = WithFace(layer.BaseFont, face);
        copy.SetSpacing(TextServer.SpacingType.Glyph, Tight ? 0 : layer.GetSpacing(TextServer.SpacingType.Glyph));
        return copy;
    }

    static Font Localize(Font original, FontType type, bool title)
    {
        var face = original;
        while (face is FontVariation layer && layer.BaseFont != null) face = layer.BaseFont;
        var path = face.ResourcePath ?? "";
        // Spectral Bold already covers Ukrainian. Keep its native outlines and tracking.
        if (path.EndsWith("/spectral_bold.ttf", StringComparison.OrdinalIgnoreCase)) return original;
        bool bold = title || type == FontType.Bold || face.GetFontWeight() >= 600 ||
                    path.IndexOf("bold", StringComparison.OrdinalIgnoreCase) >= 0;
        if ((path.IndexOf("kreon_", StringComparison.OrdinalIgnoreCase) >= 0 ||
            string.Equals(face.GetFontName(), "Kreon", StringComparison.OrdinalIgnoreCase) ||
            path.IndexOf("fira_sans_extra_condensed", StringComparison.OrdinalIgnoreCase) >= 0 ||
            face.GetFontName() == "Fira Sans Extra Condensed"))
            return WithFace(original, Slab(bold));

        if (face.HasChar('Ї') && face.HasChar('ґ') && face.HasChar('є')) return original;
        // Other faces keep their Latin glyphs. A bare fallback loses glyph spacing.
        var copy = original is FontVariation v ? (FontVariation)v.Duplicate() :
            new FontVariation { BaseFont = original };
        if (Tight) copy.SetSpacing(TextServer.SpacingType.Glyph, 0);
        var fallbacks = new Godot.Collections.Array<Font> { WithFace(original, Slab(bold)) };
        foreach (var fallback in original.Fallbacks) fallbacks.Add(fallback);
        copy.Fallbacks = fallbacks;
        return copy;
    }

    static bool Prefix(Control control, FontType fontType, StringName themeFontName)
    {
        if (LocManager.Instance?.Language != Lang) return true;
        try
        {
            var now = control.GetThemeFont(themeFontName); if (now == null) return true;
            // Native Kreon keeps the outlined question mark clean on unknown cards.
            if (control.Name.ToString() == "EnergyLabel") return false;
            bool title = Tight && control.Name.ToString() == "TitleLabel" && control.GetParent()?.Name.ToString() == "CardContainer";
            // The in-game menu needs one extra pixel to match English Kreon.
            bool menu = LauncherMetrics && control.GetParent() is MegaCrit.Sts2.Core.Nodes.Screens.MainMenu.NMainMenuTextButton;
            if (!Made.TryGetValue((now, fontType, title, menu), out var font))
            {
                font = Localize(now, fontType, title);
                // V3 already compensates for game rendering separately in Regular and Bold.
                // Card titles and main menu buttons use the extra pixel.
                // Localize returns a fresh variation or a shared FontFile. Never edit a shared face.
                if (LauncherMetrics && font != now)
                {
                    var spaced = font as FontVariation ?? new FontVariation { BaseFont = font };
                    spaced.SetSpacing(TextServer.SpacingType.Glyph, title || menu ? 1 : 0);
                    font = spaced;
                }
                Made[(now, fontType, title, menu)] = Made[(font, fontType, title, menu)] = font;
            }
            if (font != now) control.AddThemeFontOverride(themeFontName, font);
            return false;
        }
        catch (Exception e) { if (!_reported) GD.PrintErr("Ukrainian font: " + e); _reported = true; return true; }
    }
}

// NGame keeps the inspector outside the menu. Its labels get their locale
// fonts in _Ready, which would otherwise run only on the first inspection.
[HarmonyPatch(typeof(MegaCrit.Sts2.Core.Nodes.NGame), nameof(MegaCrit.Sts2.Core.Nodes.NGame.Relocalize))]
static class InspectorLocale
{
    static void Postfix(MegaCrit.Sts2.Core.Nodes.NGame __instance)
    {
        var screen = __instance.InspectCardScreen;
        if (screen == null) return;
        if (GodotObject.IsInstanceValid(screen) && !screen.IsQueuedForDeletion())
        {
            // A visible inspector owns input bindings and the active screen context.
            if (screen.Visible) return;
            screen.QueueFree();
        }
        __instance.InspectCardScreen = null;
    }
}

/// <summary>The names in the game's list of languages.</summary>
[HarmonyPatch(typeof(NLanguageDropdown), nameof(NLanguageDropdown.GetLanguageNameForCode))]
static class Names
{
#if REPLACE
    static void Postfix(string languageCode, ref string __result) { if (string.Equals(languageCode, "rus", StringComparison.OrdinalIgnoreCase)) __result = "Українська"; }
#else
    /// <summary>With both ways on, the replaced language must not have the same name as this one.</summary>
    [HarmonyPriority(Priority.Last)]
    static void Postfix(string languageCode, ref string __result) { if (!string.Equals(languageCode, "ukr", StringComparison.OrdinalIgnoreCase) && __result == "Українська") __result = "Українська (заміна)"; }
#endif
}
