global using System;
global using System.Collections.Generic;
global using System.Linq;
global using System.Threading.Tasks;
global using Godot;
global using HarmonyLib;
global using MegaCrit.Sts2.Core.CardSelection;
global using MegaCrit.Sts2.Core.Combat;
global using MegaCrit.Sts2.Core.Commands;
global using MegaCrit.Sts2.Core.Commands.Builders;
global using MegaCrit.Sts2.Core.Entities.Cards;
global using MegaCrit.Sts2.Core.Entities.Characters;
global using MegaCrit.Sts2.Core.Entities.Creatures;
global using MegaCrit.Sts2.Core.Entities.Players;
global using MegaCrit.Sts2.Core.Entities.Potions;
global using MegaCrit.Sts2.Core.Entities.Powers;
global using MegaCrit.Sts2.Core.Entities.Relics;
global using MegaCrit.Sts2.Core.HoverTips;
global using MegaCrit.Sts2.Core.Localization;
global using MegaCrit.Sts2.Core.Localization.DynamicVars;
global using MegaCrit.Sts2.Core.Models;
global using MegaCrit.Sts2.Core.Nodes.Combat;
global using MegaCrit.Sts2.Core.Nodes.Rooms;
global using MegaCrit.Sts2.Core.Rooms;
global using MegaCrit.Sts2.Core.ValueProps;
global using Ctx = MegaCrit.Sts2.Core.GameActions.Multiplayer.PlayerChoiceContext;
using System.Reflection;
using System.Reflection.Emit;
using System.Text.Json;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Modding;

namespace HeroKit;

/// <summary>
/// Runs heroes, cards, powers, relics and potions described by data (kit.json in the package of the mod).
/// The editor copies this library into every mod it builds and gives the copy its own assembly name, so no compiler is needed.
/// The game wants one class per card, relic, power and potion: small empty classes are made here when the mod loads.
/// </summary>
[ModInitializer("Init")]
public static class Kit
{
    public const string Prefix = "HK_";
    /// <summary>Name of the animation trigger of an own clip; other mods listen to plain words such as "enter".</summary>
    public static string Cue(string clip) => Clips.Contains(clip) ? Id + ":" + clip : clip;
    public static string Id;
    public static N Data;
    public static readonly Dictionary<string, N> Items = new();          // class name -> its data
    public static readonly Dictionary<string, Type> Types = new();       // class name -> class
    public static readonly HashSet<string> Clips = new();
    public static N Hero => Data["hero"];
    public static bool HasHero => Hero.Exists;
    public static bool Mine(CharacterModel c) => c is KitHero;
    public static bool Mine(Player p) => p?.Character is KitHero;
    static ModuleBuilder module;

    public static void Log(string s) => GD.Print("HEROKIT ", Id, " ", s);

    public static void Init()
    {
        var me = typeof(Kit).Assembly; var name = me.GetName().Name; Id = name.StartsWith(Prefix) ? name.Substring(Prefix.Length) : name;
        var file = "res://" + Id + "/kit.json";
        Data = new N(Godot.FileAccess.FileExists(file) ? JsonDocument.Parse(Godot.FileAccess.GetFileAsString(file)).RootElement : default);
        foreach (var c in Data["clips"].List) Clips.Add(c.Str);
        var content = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName(Id), AssemblyBuilderAccess.Run); module = content.DefineDynamicModule("content");
        Make("cards", typeof(KitCard)); Make("powers", typeof(KitPower)); Make("relics", typeof(KitRelic)); Make("potions", typeof(KitPotion));
        if (HasHero)
        {
            var n = Hero.S("cls");
            Items[n + "Cards"] = Items[n + "Relics"] = Items[n + "Potions"] = Items[n] = Hero;
            Define(n + "Cards", typeof(KitCardPool)); Define(n + "Relics", typeof(KitRelicPool)); Define(n + "Potions", typeof(KitPotionPool)); Define(n, typeof(KitHero));
        }
        var h = new Harmony("herokit." + Id);
        foreach (var t in me.GetTypes().Where(t => t.GetCustomAttributes(typeof(HarmonyPatch), false).Length > 0))
        {
            if (t.GetCustomAttribute<HeroOnlyAttribute>() != null && !HasHero) continue;
            try { h.CreateClassProcessor(t).Patch(); } catch (Exception e) { Log("PATCH FAILED " + t.Name + " " + e.Message); }
        }
        // new cards, relics and potions for heroes that already exist
        foreach (var kind in new[] { "cards", "relics", "potions" })
            foreach (var x in Data[kind].List)
                if (x.S("hero") is string to && to != "" && FindPool(to, kind) is Type pool) ModHelper.AddModelToPool(pool, Types[x.S("id")]);
        // the finished types report another assembly object than the builder does
        try { if (Types.Count > 0) MegaCrit.Sts2.Core.Modding.ModManager.AssociateAssemblyWithMod(Id, Types.Values.First().Assembly); } catch (Exception e) { Log("content is not tied to the mod: " + e.Message); }
        Log($"ready: {Types.Count} classes, {Clips.Count} clips");
    }
    static void Make(string kind, Type parent) { foreach (var x in Data[kind].List) { Items[x.S("id")] = x; Define(x.S("id"), parent); } }
    static void Define(string name, Type parent)
    {
        var b = module.DefineType("HeroKitContent." + name, TypeAttributes.Public | TypeAttributes.Class | TypeAttributes.Sealed, parent);
        var il = b.DefineConstructor(MethodAttributes.Public, CallingConventions.Standard, Type.EmptyTypes).GetILGenerator();
        il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldstr, name);
        il.Emit(OpCodes.Call, parent.GetConstructor(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { typeof(string) }, null)); il.Emit(OpCodes.Ret);
        Types[name] = b.CreateType();
    }
    /// <summary>The pool class of another hero: IRONCLAD -> IroncladCardPool, a modded hero is asked for it.</summary>
    static Type FindPool(string hero, string kind)
    {
        foreach (var t in typeof(CharacterModel).Assembly.GetTypes().Concat(AppDomain.CurrentDomain.GetAssemblies().Where(a => !a.IsDynamic && a != typeof(CharacterModel).Assembly && a.GetReferencedAssemblies().Any(r => r.Name == "sts2")).SelectMany(Safe)))
            if (!t.IsAbstract && t.IsSubclassOf(typeof(CharacterModel)) && StringHelper.Slugify(t.Name) == hero)
            {
                // the getter is "return ModelDb.CardPool<X>()": X is read from its code, because models do not exist yet
                var get = t.GetProperty(kind == "cards" ? "CardPool" : kind == "relics" ? "RelicPool" : "PotionPool").GetGetMethod();
                foreach (var i in PatchProcessor.GetOriginalInstructions(get)) if (i.operand is MethodInfo m && m.IsGenericMethod) return m.GetGenericArguments()[0];
            }
        Log("no pool for " + hero); return null;
    }
    static Type[] Safe(Assembly a) { try { return a.GetTypes(); } catch { return Type.EmptyTypes; } }

    public static T Find<T>(string entry) where T : AbstractModel
    {
        if (string.IsNullOrEmpty(entry)) return null;
        var category = typeof(T) == typeof(CardModel) ? "CARD" : typeof(T) == typeof(PowerModel) ? "POWER" : typeof(T) == typeof(RelicModel) ? "RELIC" : typeof(T) == typeof(PotionModel) ? "POTION" : typeof(T) == typeof(OrbModel) ? "ORB" : "CHARACTER";
        var m = ModelDb.GetByIdOrNull<T>(new ModelId(category, entry)); if (m == null) Log("unknown " + category + " " + entry); return m;
    }
}
[AttributeUsage(AttributeTargets.Class)] public class HeroOnlyAttribute : Attribute { }

/// <summary>A forgiving reader of JSON: what is missing is empty or zero.</summary>
public readonly struct N
{
    readonly JsonElement e;
    public N(JsonElement x) => e = x;
    public bool Exists => e.ValueKind != JsonValueKind.Undefined && e.ValueKind != JsonValueKind.Null;
    public N this[string k] => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v) ? new N(v) : default;
    public N At(int i) => e.ValueKind == JsonValueKind.Array && i < e.GetArrayLength() ? new N(e[i]) : default;
    public IEnumerable<N> List => e.ValueKind == JsonValueKind.Array ? e.EnumerateArray().Select(x => new N(x)) : Array.Empty<N>();
    public IEnumerable<(string, N)> Map => e.ValueKind == JsonValueKind.Object ? e.EnumerateObject().Select(x => (x.Name, new N(x.Value))) : Array.Empty<(string, N)>();
    public string Str => e.ValueKind == JsonValueKind.String ? e.GetString() : "";
    public decimal Num => e.ValueKind == JsonValueKind.Number ? e.GetDecimal() : 0;
    public string S(string k, string other = "") => this[k].Str is string s && s != "" ? s : other;
    public int I(string k, int other = 0) => this[k].e.ValueKind == JsonValueKind.Number ? (int)this[k].Num : other;
    public float F(string k, float other = 0) => this[k].e.ValueKind == JsonValueKind.Number ? (float)this[k].Num : other;
    public bool B(string k) => this[k].e.ValueKind == JsonValueKind.True;
    public bool Is(string k) => this[k].Exists;
    public T E<T>(string k, T other = default) where T : struct => Enum.TryParse<T>(S(k), out var v) ? v : other;
    /// <summary>a number written as [normal, upgraded] or as one number</summary>
    public decimal V(string k, bool up) { var v = this[k]; return v.e.ValueKind == JsonValueKind.Array ? v.At(up && v.e.GetArrayLength() > 1 ? 1 : 0).Num : v.Num; }
}

[HarmonyPatch(typeof(ReflectionHelper), "ModTypes", MethodType.Getter)]
static class SeeTypes
{
    static Type[] made, given;
    static void Postfix(ref Type[] __result) { if (__result == null) return; if (given != __result) { given = __result; made = __result.Concat(Kit.Types.Values.Except(__result)).ToArray(); } __result = made; }
}
