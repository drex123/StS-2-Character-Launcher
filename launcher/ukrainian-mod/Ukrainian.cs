using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.Fonts;
using MegaCrit.Sts2.Core.Localization.Fonts.FontPathSets;
using MegaCrit.Sts2.Core.Modding;
using SmartFormat.Utilities;

namespace UkrainianLanguage;

// Adds "ukr" to the game's own list of languages. The launcher puts texts.ua (one JSON: table -> key -> text) beside this dll.
// The game knows the name "Українська" already. What is missing in texts.ua stays English. Nothing is written anywhere.
[ModInitializer("Start")]
public static class Ukrainian
{
    public const string Lang = "ukr", Culture = "uk";
    static Dictionary<string, Dictionary<string, string>> _texts;

    public static void Start()
    {
        try
        {
            _texts = Read(File.ReadAllText(Path.Combine(Path.GetDirectoryName(typeof(Ukrainian).Assembly.Location) ?? "", "texts.ua")));
            Register();
            new Harmony("UkrainianLanguage").PatchAll(typeof(Ukrainian).Assembly);
            LocManager.Languages.Insert(LocManager.Languages.IndexOf("tur") + 1, Lang); // last: the language shows only when everything else worked
        }
        catch (Exception e) { GD.PrintErr("UkrainianLanguage: the language is not added. " + e.Message); }
    }

    static void Register()
    {
        const BindingFlags hidden = BindingFlags.NonPublic | BindingFlags.Static;
        ((Dictionary<string, string>)typeof(LocManager).GetField("_cultureCodeByLanguage", hidden).GetValue(null))[Lang] = Culture;
        ((Dictionary<string, FontPathSet>)typeof(FontManager).GetField("_languageFontPathSets", hidden).GetValue(null))[Lang] = new RusFontPathSet(); // the game's own Cyrillic fonts
        PluralRules.IsoLangToDelegate[Culture] = Plural;
    }

    public static Dictionary<string, Dictionary<string, string>> Read(string json)
    {
        var all = new Dictionary<string, Dictionary<string, string>>();
        using var d = JsonDocument.Parse(json);
        foreach (var t in d.RootElement.EnumerateObject())
        {
            var table = all[t.Name] = new Dictionary<string, string>();
            foreach (var e in t.Value.EnumerateObject()) if (e.Value.ValueKind == JsonValueKind.String) table[e.Name] = e.Value.GetString();
        }
        return all;
    }

    /// <summary>Three forms: 1 картка, 2 картки, 5 карток. Two and four forms come from English texts and keep the English rule.</summary>
    public static int Plural(decimal value, int count)
    {
        if (count == 2) return value == 1m ? 0 : 1;
        if (count == 4) return value < 0m ? 0 : value == 0m ? 1 : value == 1m ? 2 : 3;
        if (count != 3) return -1;
        decimal n = Math.Abs(value); if (n != decimal.Truncate(n)) return 1;
        decimal ten = n % 10m, hundred = n % 100m;
        return ten == 1m && hundred != 11m ? 0 : ten >= 2m && ten <= 4m && (hundred < 12m || hundred > 14m) ? 1 : 2;
    }

    /// <summary>Our characters keep their Ukrainian texts under "rus", as the replaced language does.</summary>
    public static bool IsUkrainian(string s) => s.IndexOfAny("іїєґІЇЄҐ".ToCharArray()) >= 0 && s.IndexOfAny("ыэъёЫЭЪЁ".ToCharArray()) < 0;

    internal static void Fill(Dictionary<string, LocTable> tables)
    {
        foreach (var t in _texts) if (tables.TryGetValue(t.Key, out var table)) table.MergeWith(Good(t.Key, t.Value));
        foreach (var id in ModManager.Mods.Where(m => m.state == ModLoadState.Loaded && m.manifest?.id != null).Select(m => m.manifest.id))
            try
            {
                var found = new Dictionary<string, Dictionary<string, string>>();
                foreach (var name in tables.Keys)
                {
                    if (Godot.FileAccess.FileExists($"res://{id}/localization/{Lang}/{name}.json")) { found.Clear(); break; } // the game has loaded these itself
                    var path = $"res://{id}/localization/rus/{name}.json"; if (!Godot.FileAccess.FileExists(path)) continue;
                    using var f = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Read); if (f == null) continue;
                    foreach (var t in Read("{\"" + name + "\":" + f.GetAsText() + "}")) found[t.Key] = t.Value;
                }
                if (found.Count == 0 || !IsUkrainian(string.Concat(found.Values.SelectMany(t => t.Values)))) continue;
                foreach (var t in found) tables[t.Key].MergeWith(Good(t.Key, t.Value));
            }
            catch (Exception e) { GD.PrintErr($"UkrainianLanguage: texts of {id} are skipped. {e.Message}"); }
    }

    /// <summary>A text with a broken placeholder is left out, so the English one shows.</summary>
    static Dictionary<string, string> Good(string table, Dictionary<string, string> texts)
    {
        var good = new Dictionary<string, string>(texts.Count);
        foreach (var t in texts)
            if (t.Key.StartsWith("EXTENSION.") || LocValidator.ValidateFormatString(t.Value, out string wrong)) good[t.Key] = t.Value;
            else GD.PrintErr($"UkrainianLanguage: {table}/{t.Key} is skipped. {wrong}");
        return good;
    }

    internal static int Count => _texts.Values.Sum(t => t.Count);
}

[HarmonyPatch(typeof(LocManager), "LoadTablesFromPath")]
static class Tables
{
    static void Postfix(string language, (Dictionary<string, LocTable> tables, bool overridesActive, List<LocValidationError> validationErrors) __result)
    {
        if (language != Ukrainian.Lang) return;
        try { Ukrainian.Fill(__result.tables); } catch (Exception e) { GD.PrintErr("UkrainianLanguage: " + e); }
    }
}

/// <summary>Without a number of its own the language would get the "unfinished" sign in the list.</summary>
[HarmonyPatch(typeof(LocManager), nameof(LocManager.GetLanguageCompletion))]
static class Completion
{
    static void Postfix(string language, Dictionary<string, int> ____languageKeyCount, ref float __result)
    {
        if (language == Ukrainian.Lang && ____languageKeyCount.TryGetValue("eng", out int all) && all > 0) __result = Math.Min(1f, (float)Ukrainian.Count / all);
    }
}
