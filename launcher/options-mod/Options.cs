using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Screens.CardLibrary;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using MegaCrit.Sts2.Core.Nodes.Screens.PotionLab;
using MegaCrit.Sts2.Core.Nodes.Screens.RelicCollection;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Timeline;
using MegaCrit.Sts2.Core.Timeline.Epochs;
using MegaCrit.Sts2.Core.Unlocks;

namespace LauncherOptions;

// The launcher writes options.txt (one ticked option per line) next to this dll.
// Everything here changes only what the running game sees. Nothing is written into the saved progress.
public static class Ticked
{
    private static readonly HashSet<string> _on = Read();
    public static readonly bool Characters = _on.Contains("characters");
    public static readonly bool Modes = _on.Contains("modes");
    public static readonly bool Ascensions = _on.Contains("ascensions");
    public static readonly bool Content = _on.Contains("content");
    public static readonly bool Compendium = _on.Contains("compendium");
    public static readonly bool SkipLogo = _on.Contains("skiplogo");

    private static HashSet<string> Read()
    {
        try
        {
            string game = Path.GetDirectoryName(Godot.OS.GetExecutablePath());
            string file = Path.Combine(game, "mods", "LauncherOptions", "options.txt");
            var set = File.ReadAllLines(file).Select(l => l.Trim()).Where(l => l.Length > 0).ToHashSet();
            Godot.GD.Print("LauncherOptions: ", string.Join(", ", set));
            return set;
        }
        catch (Exception e)
        {
            Godot.GD.Print("LauncherOptions: no options (", e.Message, ")");
            return new HashSet<string>();
        }
    }
}

[HarmonyPatch(typeof(UnlockState), nameof(UnlockState.Characters), MethodType.Getter)]
static class AllCharacters
{
    static void Postfix(ref IEnumerable<CharacterModel> __result)
    {
        if (Ticked.Characters) __result = ModelDb.AllCharacters;
    }
}

[HarmonyPatch(typeof(ProgressState), nameof(ProgressState.IsEpochRevealed))]
static class AllModes
{
    public static readonly HashSet<string> Ids = new()
    {
        EpochModel.GetId<DailyRunEpoch>(), EpochModel.GetId<CustomAndSeedsEpoch>(),
#if !STABLE // the stable game has neither these modes nor the Fool yet
        EpochModel.GetId<BlitzEpoch>(), EpochModel.GetId<DreadEpoch>(),
#endif
    };
    static void Postfix(string epochId, ref bool __result)
    {
        if (Ticked.Modes && Ids.Contains(epochId)) __result = true;
    }
}

[HarmonyPatch(typeof(StartRunLobby), "IsAscensionEpochRevealed")]
static class AscensionPanelVisible
{
    static void Postfix(ref bool __result)
    {
        if (Ticked.Ascensions) __result = true;
    }
}

// The limits are read from the save by several screens. The getters themselves must stay honest, because saving
// uses them too, so only the readers in these classes are redirected.
[HarmonyPatch]
static class AllAscensions
{
    static readonly Dictionary<MethodInfo, MethodInfo> _swap = new()
    {
        [AccessTools.PropertyGetter(typeof(CharacterStats), "MaxAscension")] = AccessTools.Method(typeof(AllAscensions), nameof(Single)),
        [AccessTools.PropertyGetter(typeof(ProgressState), "MaxMultiplayerAscension")] = AccessTools.Method(typeof(AllAscensions), nameof(Multi)),
#if !STABLE
        [AccessTools.PropertyGetter(typeof(ProgressState), "MaxBlitzAscension")] = AccessTools.Method(typeof(AllAscensions), nameof(Blitz)),
#endif
    };
    static int Single(CharacterStats s) => Ticked.Ascensions ? 10 : s.MaxAscension;
    static int Multi(ProgressState p) => Ticked.Ascensions ? 10 : p.MaxMultiplayerAscension;
#if !STABLE
    static int Blitz(ProgressState p) => Ticked.Ascensions ? 5 : p.MaxBlitzAscension;
#endif

    static IEnumerable<MethodBase> TargetMethods()
    {
        var roots = new[]
        {
            typeof(StartRunLobby), typeof(JoinFlow), typeof(NAscensionPanel), typeof(NCharacterSelectScreen),
            typeof(MegaCrit.Sts2.Core.Nodes.Screens.CustomRun.NCustomRunScreen),
#if !STABLE
            typeof(MegaCrit.Sts2.Core.Nodes.Screens.Blitz.NBlitzScreen),
#endif
            typeof(MegaCrit.Sts2.Core.Nodes.Screens.DailyRun.NDailyRunScreen),
#if !STABLE
            typeof(MegaCrit.Sts2.Core.Nodes.Screens.Dread.NDreadScreen),
#endif
        };
        var flags = BindingFlags.DeclaredOnly | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        foreach (var type in roots.Concat(roots.SelectMany(t => t.GetNestedTypes(flags))))
        {
            if (type.ContainsGenericParameters) continue;
            foreach (var method in type.GetMethods(flags))
            {
                if (method.IsAbstract || method.ContainsGenericParameters || method.GetMethodBody() == null) continue;
                if (PatchProcessor.GetOriginalInstructions(method).Any(i => i.operand is MethodInfo m && _swap.ContainsKey(m)))
                    yield return method;
            }
        }
    }

    static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
    {
        foreach (var i in code)
        {
            if (i.operand is MethodInfo m && _swap.TryGetValue(m, out var mine))
            {
                i.opcode = OpCodes.Call;
                i.operand = mine;
            }
            yield return i;
        }
    }
}

[HarmonyPatch(typeof(UnlockState), MethodType.Constructor, typeof(ProgressState))]
static class AllContent
{
    // While a compendium page is being filled everything counts as unlocked.
    public static int Showing;

    static void Postfix(HashSet<string> ____unlockedEpochIds)
    {
        // A co-op host lets a player in only if this list, sent on joining, has the mode.
        if (Ticked.Modes) ____unlockedEpochIds.UnionWith(AllModes.Ids);
        if (!Ticked.Content && Showing == 0) return;
        // Characters have a tick of their own.
        var heroes = new HashSet<string>
        {
            EpochModel.GetId<Silent1Epoch>(), EpochModel.GetId<Regent1Epoch>(), EpochModel.GetId<Necrobinder1Epoch>(),
            EpochModel.GetId<Defect1Epoch>(),
#if !STABLE
            EpochModel.GetId<Fool1Epoch>(),
#endif
        };
        foreach (string id in EpochModel.AllEpochIds)
            if (!heroes.Contains(id)) ____unlockedEpochIds.Add(id);
    }
}

[HarmonyPatch]
static class CompendiumPages
{
    static IEnumerable<MethodBase> TargetMethods() => new MethodBase[]
    {
        AccessTools.Method(typeof(NCardLibraryGrid), "RefreshVisibility"),
        AccessTools.Method(typeof(NPotionLab), "LoadPotions"),
        AccessTools.Method(typeof(NRelicCollection), "LoadRelics"),
    };
    static void Prefix() { if (Ticked.Compendium) AllContent.Showing++; }
    static void Finalizer() { if (Ticked.Compendium) AllContent.Showing--; }
}

[HarmonyPatch(typeof(ProgressState))]
static class CompendiumSeen
{
    static HashSet<ModelId> _cards, _relics, _potions;

    [HarmonyPostfix, HarmonyPatch(nameof(ProgressState.DiscoveredCards), MethodType.Getter)]
    static void Cards(ref IReadOnlySet<ModelId> __result)
    {
        if (Ticked.Compendium) __result = _cards ??= ModelDb.AllCards.Select(c => c.Id).ToHashSet();
    }

    [HarmonyPostfix, HarmonyPatch(nameof(ProgressState.DiscoveredRelics), MethodType.Getter)]
    static void Relics(ref IReadOnlySet<ModelId> __result)
    {
        if (Ticked.Compendium) __result = _relics ??= ModelDb.AllRelics.Select(c => c.Id).ToHashSet();
    }

    [HarmonyPostfix, HarmonyPatch(nameof(ProgressState.DiscoveredPotions), MethodType.Getter)]
    static void Potions(ref IReadOnlySet<ModelId> __result)
    {
        if (Ticked.Compendium) __result = _potions ??= ModelDb.AllPotions.Select(c => c.Id).ToHashSet();
    }
}

[HarmonyPatch(typeof(NGame), "LaunchMainMenu")]
static class NoLogo
{
    static void Prefix(ref bool skipLogo) => skipLogo |= Ticked.SkipLogo;
}
