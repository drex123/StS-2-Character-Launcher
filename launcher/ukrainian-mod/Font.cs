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

// The game's own font with Roboto Slab for the Cyrillic letters. The same source goes into both mods, each for its own language only:
// UkrainianLanguage.dll ("ukr") and UkrainianFont.dll (REPLACE: "rus" with Ukrainian texts put in its place).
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
    static readonly Dictionary<Font, Font> Made = new();
    static readonly Dictionary<bool, FontFile> Loaded = new();
    static bool _failed;

    internal static byte[] Data(bool bold)
    {
        using var s = typeof(Fonts).Assembly.GetManifestResourceStream(bold ? "bold" : "regular"); var b = new byte[s.Length]; s.ReadExactly(b); return b;
    }
    static FontFile Slab(bool bold)
    {
        if (Loaded.TryGetValue(bold, out var f)) return f;
        var like = ResourceLoader.Load<FontFile>("res://fonts/kreon_regular.ttf"); // drawn in the same way as the game's own
        return Loaded[bold] = new FontFile
        {
            Data = Data(bold), Antialiasing = like.Antialiasing, Hinting = like.Hinting, GenerateMipmaps = like.GenerateMipmaps,
            MultichannelSignedDistanceField = like.MultichannelSignedDistanceField, MsdfSize = like.MsdfSize, MsdfPixelRange = like.MsdfPixelRange
        };
    }
    /// <summary>False: done here. True: the game puts its usual Cyrillic font, also after any error.</summary>
    static bool Prefix(Control control, FontType fontType, StringName themeFontName)
    {
        if (_failed || LocManager.Instance?.Language != Lang) return true;
        try
        {
            var now = control.GetThemeFont(themeFontName); if (now == null) return true;
            if (!Made.TryGetValue(now, out var font))
            {
                var source = (now as FontVariation)?.BaseFont ?? now; if (source.HasChar('Ї') && source.HasChar('ґ') && source.HasChar('є')) return false;
                bool bold = fontType == FontType.Bold || source.GetFontWeight() >= 600 || source.ResourcePath.Contains("bold");
                var v = now is FontVariation old ? (FontVariation)old.Duplicate() : new FontVariation { BaseFont = now };
                v.Fallbacks = new Godot.Collections.Array<Font> { Slab(bold) }; font = Made[now] = Made[v] = v;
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
