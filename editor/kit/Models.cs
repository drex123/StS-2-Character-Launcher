namespace HeroKit;

public abstract class KitCard : CardModel
{
    public readonly string Key;
    protected N D => Kit.Items[Key];
    protected KitCard(string key) : base(Kit.Items[key].I("cost"), Kit.Items[key].E("type", CardType.Skill), Kit.Items[key].E("rarity", CardRarity.Common), Kit.Items[key].E("target", TargetType.Self)) => Key = key;
    bool Hidden => D.B("secret") || D.S("rarity") == "Token";
    public override CardPoolModel Pool => !Hidden ? base.Pool : D.S("hero") != "" ? Kit.Find<CharacterModel>(D.S("hero"))?.CardPool ?? base.Pool : Kit.HasHero ? AddHero.Hero.CardPool : base.Pool;
    protected override bool HasEnergyCostX => D.B("costX");
    public override bool HasStarCostX => D.B("starX");
    public override int CanonicalStarCost => D.Is("star") ? D.I("star") : -1;
    string Art => $"res://{Kit.Id}/art/{Key}.ctex";
    public override string PortraitPath => Art;
    public override string BetaPortraitPath => Art;
    protected override string PortraitPngPath => Art;
    public override IEnumerable<CardKeyword> CanonicalKeywords => D["kw"].List.Select(k => Enum.Parse<CardKeyword>(k.Str)).ToArray();
    protected override HashSet<CardTag> CanonicalTags => D["tags"].List.Select(k => Enum.Parse<CardTag>(k.Str)).ToHashSet();
    protected override IEnumerable<DynamicVar> CanonicalVars => Vars.Of(D["play"], false);
    public override bool GainsBlock => Vars.Any(D["play"], "block");
    public override CardMultiplayerConstraint MultiplayerConstraint => D.B("mp") ? CardMultiplayerConstraint.MultiplayerOnly : CardMultiplayerConstraint.None;
    protected override IEnumerable<IHoverTip> ExtraHoverTips => Vars.Tips(D["play"]);
    protected override bool IsPlayable => !D["need"].Exists || !IsMutable || Owner == null || Acts.Check(D["need"], Env.For(this));
    protected override bool ShouldGlowGoldInternal => D["glow"].Exists && IsMutable && Owner != null && Acts.Check(D["glow"], Env.For(this));
    protected override async Task OnPlay(Ctx c, CardPlay play)
    {
        var e = Env.For(this); e.C = c; e.Play = play; e.Target = play.Target;
        if (Type != CardType.Attack || D.S("anim") != "") await CreatureCmd.TriggerAnim(Owner.Creature, Kit.Cue(D.S("anim", Type == CardType.Power ? "PowerUp" : "Cast")), Type == CardType.Attack ? 0 : Owner.Character.CastAnimDelay);
        await Acts.Run(D["play"], e);
    }
    protected override void OnUpgrade()
    {
        Vars.Upgrade(D["play"], DynamicVars);
        if (D.Is("costUp") && !D.B("costX")) EnergyCost.UpgradeBy(D.I("costUp") - D.I("cost"));
        if (D.Is("starUp") && D.Is("star") && !D.B("starX")) UpgradeStarCostBy(D.I("starUp") - D.I("star"));
        foreach (var k in D["kwAdd"].List) AddKeyword(Enum.Parse<CardKeyword>(k.Str));
        foreach (var k in D["kwDel"].List) RemoveKeyword(Enum.Parse<CardKeyword>(k.Str));
    }
}

public abstract class KitPotion : PotionModel
{
    public readonly string Key;
    N D => Kit.Items[Key];
    protected KitPotion(string key) => Key = key;
    public override PotionRarity Rarity => D.E("rarity", PotionRarity.Common);
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => D.E("target", TargetType.Self);
    protected override IEnumerable<DynamicVar> CanonicalVars => Vars.Of(D["play"], false);
    public override IEnumerable<IHoverTip> ExtraHoverTips => Vars.Tips(D["play"]);
    protected override Task OnUse(Ctx c, Creature target) => Acts.Run(D["play"], new Env { C = c, P = Owner, Me = Owner.Creature, Target = target, Src = this, Vars = DynamicVars });
}

public abstract class KitHero : CharacterModel
{
    public readonly string Key;
    static N D => Kit.Hero;
    protected KitHero(string key) => Key = key;
    static Color Col(string k, string other) => new(D["colors"].S(k, other));
    public override CharacterGender Gender => D.E("gender", CharacterGender.Neutral);
    protected override CharacterModel UnlocksAfterRunAs => null;
    public override Color NameColor => Col("main", "E0375A");
    public override Color EnergyLabelOutlineColor => Col("dark", "301018");
    public override Color DialogueColor => Col("dark", "301018");
    public override Color MapDrawingColor => Col("main", "E0375A");
    public override Color RemoteTargetingLineColor => Col("main", "E0375A");
    public override Color RemoteTargetingLineOutline => Col("dark", "301018");
    public override int StartingHp => D.I("hp", 75);
    public override int StartingGold => D.I("gold", 99);
    public override int MaxEnergy => D.I("energy", 3);
    public override int BaseOrbSlotCount => D.I("orbs");
    public override bool ShouldAlwaysShowStarCounter => D.B("stars");
    public override CardPoolModel CardPool => (CardPoolModel)Get("Cards");
    public override RelicPoolModel RelicPool => (RelicPoolModel)Get("Relics");
    public override PotionPoolModel PotionPool => (PotionPoolModel)Get("Potions");
    AbstractModel Get(string end) => ModelDb.GetById<AbstractModel>(ModelDb.GetId(Kit.Types[Key + end]));
    public override IEnumerable<CardModel> StartingDeck => D["deck"].List.SelectMany(x => Enumerable.Repeat(Kit.Find<CardModel>(x.S("id")), x.I("n", 1))).Where(x => x != null);
    public override IReadOnlyList<RelicModel> StartingRelics => D["relics"].List.Select(x => Kit.Find<RelicModel>(x.Str)).Where(x => x != null).ToArray();
    public override float AttackAnimDelay => D.F("attackDelay", .17f);
    public override float CastAnimDelay => D.F("castDelay", .21f);
    public override string CharacterSelectSfx => Sound.Has("select") ? Sound.Tag + "select" : Base.CharacterSelectSfx;
    public override string CharacterTransitionSfx => Base.CharacterTransitionSfx;
    public override string DeathSfx => Sound.Has("death") ? Sound.Tag + "death" : Base.DeathSfx;
    /// <summary>the original hero whose small scenes and missing sounds are used</summary>
    public static CharacterModel Base => Kit.Find<CharacterModel>(D.S("base", "IRONCLAD")) ?? ModelDb.Character<MegaCrit.Sts2.Core.Models.Characters.Ironclad>();
    public override List<string> GetArchitectAttackVfx() => new() { "vfx/vfx_attack_slash", "vfx/vfx_attack_blunt" };
    public override MegaCrit.Sts2.Core.Animation.CreatureAnimator GenerateAnimator(MegaCrit.Sts2.Core.Bindings.MegaSpine.MegaSprite sprite, Creature m) => Look.Animator(sprite, m, IsLowHealth);
}

public abstract class KitCardPool : CardPoolModel
{
    protected KitCardPool(string key) { }
    public override string Title => Kit.Id.ToLowerInvariant();
    public override string EnergyColorName => KitHero.Base.CardPool.EnergyColorName;
    public override string CardFrameMaterialPath => KitHero.Base.CardPool.CardFrameMaterialPath;
    public override Color DeckEntryCardColor => new(Kit.Hero["colors"].S("card", "8E1230"));
    public override Color EnergyOutlineColor => new(Kit.Hero["colors"].S("dark", "301018"));
    public override bool IsColorless => false;
    protected override CardModel[] GenerateAllCards() => Kit.Data["cards"].List.Where(x => x.S("hero") == "" && !x.B("secret") && x.S("rarity") != "Token").Select(x => (CardModel)ModelDb.GetById<AbstractModel>(ModelDb.GetId(Kit.Types[x.S("id")]))).ToArray();
}
public abstract class KitRelicPool : RelicPoolModel
{
    protected KitRelicPool(string key) { }
    public override string EnergyColorName => KitHero.Base.CardPool.EnergyColorName;
    public override Color LabOutlineColor => new(Kit.Hero["colors"].S("main", "E0375A"));
    protected override IEnumerable<RelicModel> GenerateAllRelics() => Kit.Data["relics"].List.Where(x => x.S("hero") == "").Select(x => (RelicModel)ModelDb.GetById<AbstractModel>(ModelDb.GetId(Kit.Types[x.S("id")]))).ToArray();
}
public abstract class KitPotionPool : PotionPoolModel
{
    protected KitPotionPool(string key) { }
    public override string EnergyColorName => KitHero.Base.CardPool.EnergyColorName;
    protected override IEnumerable<PotionModel> GenerateAllPotions() => Kit.Data["potions"].List.Where(x => x.S("hero") == "").Select(x => (PotionModel)ModelDb.GetById<AbstractModel>(ModelDb.GetId(Kit.Types[x.S("id")]))).ToArray();
}

/// <summary>Numbers of blocks as the game's dynamic values, so descriptions and upgrades show them.</summary>
public static class Vars
{
    public static IEnumerable<N> All(N acts) { foreach (var a in acts.List) { yield return a; foreach (var k in new[] { "then", "else", "body" }) foreach (var b in All(a[k])) yield return b; } }
    public static bool Any(N acts, string kind) => All(acts).Any(a => a.S("do") == kind);
    public static DynamicVar[] Of(N acts, bool up)
    {
        var o = new Dictionary<string, DynamicVar>();
        foreach (var a in All(acts))
        {
            var n = a.S("var"); if (n == "" || o.ContainsKey(n)) continue; var v = a.V("n", up);
            o[n] = a.S("do") switch { "damage" => new DamageVar(n, v, a.B("pure") ? ValueProp.Unpowered : ValueProp.Move), "block" => new BlockVar(n, v, a.B("pure") ? ValueProp.Unpowered : ValueProp.Move), "energy" => new EnergyVar(n, (int)v), "draw" => new CardsVar(n, (int)v), "stars" => new StarsVar(n, (int)v), "heal" => new HealVar(n, v), "loseHp" => new HpLossVar(n, v), "gold" => new GoldVar(n, (int)v), _ => new DynamicVar(n, v) };
            if (a.S("timesVar") is string t && t != "" && !o.ContainsKey(t)) o[t] = new DynamicVar(t, a.V("times", up));
        }
        return o.Values.ToArray();
    }
    public static void Upgrade(N acts, DynamicVarSet set)
    {
        var seen = new HashSet<string>();
        foreach (var a in All(acts))
            foreach (var (name, key) in new[] { ("var", "n"), ("timesVar", "times") })
                if (a.S(name) is string n && n != "" && seen.Add(n) && set.TryGetValue(n, out var v) && a.V(key, true) != a.V(key, false)) v.UpgradeValueBy(a.V(key, true) - a.V(key, false));
    }
    public static IEnumerable<IHoverTip> Tips(N acts)
    {
        var seen = new HashSet<string>(); var o = new List<IHoverTip>();
        foreach (var a in All(acts))
            try
            {
                if (a.S("power") is string p && p != "" && seen.Add(p) && Kit.Find<PowerModel>(p) is PowerModel m) o.Add(HoverTipFactory.FromPower(m));
                if (a.S("card") is string c && c != "" && seen.Add("c" + c) && Kit.Find<CardModel>(c) is CardModel k) o.Add(HoverTipFactory.FromCard(k));
            }
            catch (Exception e) { Kit.Log("tip " + e.Message); }
        return o;
    }
}
