using System.Reflection;
namespace HeroKit;

/// <summary>Changes of cards, relics, powers, potions and heroes that belong to the game or to other mods. Their files stay untouched.</summary>
[HarmonyPatch(typeof(ModelDb), "Init")]
public static class Edits
{
    static N All => Kit.Data["edits"];
    static readonly Dictionary<Type, N> ints = new(), plays = new(); static readonly HashSet<MethodBase> done = new(); static Harmony h;
    static readonly Dictionary<ModelId, N> cards = new(); static readonly HashSet<ModelId> gone = new(); static readonly Dictionary<ModelId, string> art = new();

    static void Postfix()
    {
        if (!All.Exists) return; h = new Harmony("herokit.edits." + Kit.Id); int n = 0;
        foreach (var (id, e) in All["cards"].Map) Try(id, () => { if (Kit.Find<CardModel>(id) is CardModel m) { Card(m, e); n++; } });
        foreach (var (id, e) in All["relics"].Map) Try(id, () => { if (Kit.Find<RelicModel>(id) is RelicModel m) { Common(m, e); Numbers(m.DynamicVars, e); if (e.S("rarity") != "") Getter(m, "Rarity", nameof(RelicRare)); n++; } });
        foreach (var (id, e) in All["potions"].Map) Try(id, () => { if (Kit.Find<PotionModel>(id) is PotionModel m) { Common(m, e); Numbers(m.DynamicVars, e); if (e.S("rarity") != "") Getter(m, "Rarity", nameof(PotionRare)); n++; } });
        foreach (var (id, e) in All["powers"].Map) Try(id, () => { if (Kit.Find<PowerModel>(id) is PowerModel m) { Common(m, e); Numbers(m.DynamicVars, e); n++; } });
        foreach (var (id, e) in All["heroes"].Map) Try(id, () =>
        {
            if (Kit.Find<CharacterModel>(id) is not CharacterModel m) return; ints[m.GetType()] = e; n++;
            foreach (var p in new[] { ("hp", "StartingHp"), ("gold", "StartingGold"), ("energy", "MaxEnergy"), ("orbs", "BaseOrbSlotCount") }) if (e.Is(p.Item1)) Getter(m, p.Item2, nameof(Number));
            if (e.Is("deck")) Getter(m, "StartingDeck", nameof(Deck)); if (e.Is("relics")) Getter(m, "StartingRelics", nameof(Relics));
        });
        Kit.Log("edits applied: " + n);
    }
    static void Try(string id, Action a) { try { a(); } catch (Exception e) { Kit.Log("EDIT FAILED " + id + " " + e.Message); } }
    static void Common(AbstractModel m, N e) { ints[m.GetType()] = e; if (e.B("out")) gone.Add(m.Id); if (e.B("art")) art[m.Id] = $"res://{Kit.Id}/art/{m.Id.Entry}.ctex"; }
    static void Getter(AbstractModel m, string prop, string post) { var g = AccessTools.PropertyGetter(m.GetType(), prop); g = AccessTools.DeclaredMethod(g.DeclaringType, g.Name) ?? g; if (done.Add(g)) h.Patch(g, postfix: new HarmonyMethod(typeof(Edits), post)); }
    static void Numbers(DynamicVarSet set, N e) { foreach (var (k, v) in e["vars"].Map) if (set.TryGetValue(k, out var d)) d.BaseValue = e["vars"].V(k, false); }

    static void Field(CardModel m, string prop, object v) => AccessTools.Field(typeof(CardModel), $"<{prop}>k__BackingField").SetValue(m, v);
    static void Card(CardModel m, N e)
    {
        Common(m, e); cards[m.Id] = e;
        if (e.S("rarity") != "") Field(m, "Rarity", e.E("rarity", m.Rarity)); if (e.S("type") != "") Field(m, "Type", e.E("type", m.Type)); if (e.S("target") != "") Field(m, "TargetType", e.E("target", m.TargetType));
        if (e.Is("cost")) { Field(m, "CanonicalEnergyCost", e.I("cost")); AccessTools.Field(typeof(CardModel), "_energyCost").SetValue(m, null); }
        if (e.Is("star")) Getter(m, "CanonicalStarCost", nameof(Star));
        if (e["kw"].Exists) AccessTools.Field(typeof(CardModel), "_keywords").SetValue(m, e["kw"].List.Select(k => Enum.Parse<CardKeyword>(k.Str)).ToHashSet());
        if (e["play"].Exists)
        {
            var own = m.DynamicVars.Values.ToDictionary(v => v.Name); foreach (var v in Vars.Of(e["play"], false)) own[v.Name] = v;
            var set = new DynamicVarSet(own.Values); set.InitializeWithOwner(m); AccessTools.Field(typeof(CardModel), "_dynamicVars").SetValue(m, set);
            plays[m.GetType()] = e; var play = AccessTools.Method(m.GetType(), "OnPlay"); play = AccessTools.DeclaredMethod(play.DeclaringType, "OnPlay"); if (done.Add(play)) h.Patch(play, prefix: new HarmonyMethod(typeof(Edits), nameof(Play)));
        }
        Numbers(m.DynamicVars, e);
    }
    static bool Play(CardModel __instance, Ctx __0, CardPlay __1, ref Task __result)
    {
        if (!plays.TryGetValue(__instance.GetType(), out var e)) return true;
        async Task Run()
        {
            var v = Env.For(__instance); v.C = __0; v.Play = __1; v.Target = __1.Target; var me = __instance.Owner;
            if (__instance.Type != CardType.Attack) await CreatureCmd.TriggerAnim(me.Creature, __instance.Type == CardType.Power ? "PowerUp" : "Cast", me.Character.CastAnimDelay);
            await Acts.Run(e["play"], v);
        }
        __result = Run(); return false;
    }
    static void Star(CardModel __instance, ref int __result) { if (ints.TryGetValue(__instance.GetType(), out var e) && e.Is("star")) __result = e.I("star"); }
    static void RelicRare(RelicModel __instance, ref RelicRarity __result) { if (ints.TryGetValue(__instance.GetType(), out var e)) __result = e.E("rarity", __result); }
    static void PotionRare(PotionModel __instance, ref PotionRarity __result) { if (ints.TryGetValue(__instance.GetType(), out var e)) __result = e.E("rarity", __result); }
    static void Number(CharacterModel __instance, ref int __result, MethodBase __originalMethod)
    {
        if (ints.TryGetValue(__instance.GetType(), out var e)) __result = e.I(__originalMethod.Name switch { "get_StartingHp" => "hp", "get_StartingGold" => "gold", "get_MaxEnergy" => "energy", _ => "orbs" }, __result);
    }
    static void Deck(CharacterModel __instance, ref IEnumerable<CardModel> __result) { if (ints.TryGetValue(__instance.GetType(), out var e) && e.Is("deck")) __result = e["deck"].List.SelectMany(x => Enumerable.Repeat(Kit.Find<CardModel>(x.S("id")), x.I("n", 1))).Where(x => x != null).ToArray(); }
    static void Relics(CharacterModel __instance, ref IReadOnlyList<RelicModel> __result) { if (ints.TryGetValue(__instance.GetType(), out var e) && e.Is("relics")) __result = e["relics"].List.Select(x => Kit.Find<RelicModel>(x.Str)).Where(x => x != null).ToArray(); }

    /// <summary>The first upgrade ends with the numbers of the edit, whatever the card's own code added.</summary>
    [HarmonyPatch(typeof(CardModel), "UpgradeInternal")]
    static class Upgrade
    {
        static void Prefix(CardModel __instance, out Dictionary<string, decimal> __state) => __state = cards.ContainsKey(__instance.Id) && __instance.CurrentUpgradeLevel == 0 ? __instance.DynamicVars.Values.ToDictionary(v => v.Name, v => v.BaseValue) : null;
        static void Postfix(CardModel __instance, Dictionary<string, decimal> __state)
        {
            if (__state == null || !cards.TryGetValue(__instance.Id, out var e)) return; var c = __instance;
            if (e["play"].Exists) Vars.Upgrade(e["play"], c.DynamicVars);
            foreach (var (k, _) in e["vars"].Map) if (c.DynamicVars.TryGetValue(k, out var v)) { var to = __state[k] + e["vars"].V(k, true) - e["vars"].V(k, false); if (to != v.BaseValue) v.UpgradeValueBy(to - v.BaseValue); }
            if (!c.EnergyCost.CostsX && (e.Is("costUp") || e.Is("cost"))) { int now = c.EnergyCost.GetWithModifiers(CostModifiers.None), to = e.I("costUp", e.I("cost", now)); if (to != now) c.EnergyCost.UpgradeBy(to - now); }
            if (e.Is("starUp") && c.BaseStarCost != e.I("starUp")) AccessTools.PropertySetter(typeof(CardModel), "BaseStarCost").Invoke(c, new object[] { e.I("starUp") });
            if (e["kwUp"].Exists) { var want = e["kwUp"].List.Select(k => Enum.Parse<CardKeyword>(k.Str)).ToHashSet(); foreach (var k in c.Keywords.Except(want).ToArray()) c.RemoveKeyword(k); foreach (var k in want.Except(c.Keywords).ToArray()) c.AddKeyword(k); }
        }
    }
    static Texture2D Art(AbstractModel m) => art.TryGetValue(m.Id, out var f) ? ResourceLoader.Load<Texture2D>(f, null, ResourceLoader.CacheMode.Reuse) : null;
    [HarmonyPatch(typeof(CardModel), "Portrait", MethodType.Getter)]
    static class CardArt { static void Postfix(CardModel __instance, ref Texture2D __result) => __result = Art(__instance) ?? __result; }
    [HarmonyPatch]
    static class IconArt
    {
        static IEnumerable<MethodBase> TargetMethods() => new[] { (typeof(RelicModel), "Icon"), (typeof(RelicModel), "BigIcon"), (typeof(PowerModel), "Icon"), (typeof(PowerModel), "BigIcon"), (typeof(PotionModel), "Image"), (typeof(PotionModel), "LargeImage") }.Select(x => (MethodBase)AccessTools.PropertyGetter(x.Item1, x.Item2));
        static void Postfix(AbstractModel __instance, ref Texture2D __result) => __result = Art(__instance) ?? __result;
    }
    [HarmonyPatch(typeof(CardPoolModel), "GetUnlockedCards")]
    static class NoCard { static void Postfix(ref IEnumerable<CardModel> __result) { if (gone.Count > 0) __result = __result.Where(x => !gone.Contains(x.Id)).ToArray(); } }
    [HarmonyPatch(typeof(RelicPoolModel), "GetUnlockedRelics")]
    static class NoRelic { static void Postfix(ref IEnumerable<RelicModel> __result) { if (gone.Count > 0) __result = __result.Where(x => !gone.Contains(x.Id)).ToArray(); } }
    [HarmonyPatch(typeof(PotionPoolModel), "GetUnlockedPotions")]
    static class NoPotion { static void Postfix(ref IEnumerable<PotionModel> __result) { if (gone.Count > 0) __result = __result.Where(x => !gone.Contains(x.Id)).ToArray(); } }
}
