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
// Three looks, picked in the launcher (user://launcher-ukrainian.json, "font"): Vatra Slab draws everything instead of Kreon; with "roboto" Kreon stays and Roboto Slab adds the Cyrillic letters;
// "vatra2" looks as Vatra Slab does in the launcher: its own files (fonts/v2.py) with steps that match the size at which the game draws the letters,
// none of the fixed pixels that the game's themes add after every letter, and bold card titles.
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
    static readonly Dictionary<(Font, FontType, bool), Font> Made = new();
    static readonly Dictionary<bool, FontFile> Loaded = new();
    static bool _failed;
    static readonly bool Roboto = Picked() == "roboto", Tight = Picked() == "vatra2";

    static string Picked()
    {
        try
        {
            var file = ProjectSettings.GlobalizePath("user://launcher-ukrainian.json"); if (!File.Exists(file)) return "";
            using var json = System.Text.Json.JsonDocument.Parse(File.ReadAllText(file));
            return json.RootElement.TryGetProperty("font", out var font) ? font.GetString() ?? "" : "";
        }
        catch (Exception) { return ""; }
    }

    internal static byte[] Data(bool bold)
    {
        using var s = typeof(Fonts).Assembly.GetManifestResourceStream((Roboto ? "roboto-" : Tight ? "vatra2-" : "vatra-") + (bold ? "bold" : "regular")); var b = new byte[s.Length]; s.ReadExactly(b); return b;
    }
    static FontFile Slab(bool bold)
    {
        if (Loaded.TryGetValue(bold, out var f)) return f;
        var like = ResourceLoader.Load<FontFile>(bold ? "res://fonts/kreon_bold.ttf" : "res://fonts/kreon_regular.ttf"); // drawn in the same way as the game's own
        return Loaded[bold] = new FontFile
        {
            Data = Data(bold), Antialiasing = like.Antialiasing, Hinting = like.Hinting, GenerateMipmaps = like.GenerateMipmaps,
            MultichannelSignedDistanceField = like.MultichannelSignedDistanceField, MsdfSize = like.MsdfSize, MsdfPixelRange = like.MsdfPixelRange
        };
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
        if (!Roboto && (path.IndexOf("kreon_", StringComparison.OrdinalIgnoreCase) >= 0 ||
            string.Equals(face.GetFontName(), "Kreon", StringComparison.OrdinalIgnoreCase)))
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
        if (_failed || LocManager.Instance?.Language != Lang) return true;
        try
        {
            var now = control.GetThemeFont(themeFontName); if (now == null) return true;
            // Native Kreon keeps the outlined question mark clean on unknown cards.
            if (control.Name.ToString() == "EnergyLabel") return false;
            bool title = Tight && control.Name.ToString() == "TitleLabel" && control.GetParent()?.Name.ToString() == "CardContainer";
            if (!Made.TryGetValue((now, fontType, title), out var font))
            {
                font = Localize(now, fontType, title);
                Made[(now, fontType, title)] = Made[(font, fontType, title)] = font;
            }
            if (font != now) control.AddThemeFontOverride(themeFontName, font);
            return false;
        }
        catch (Exception e) { _failed = true; GD.PrintErr("Ukrainian font: " + e.Message); return true; }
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
