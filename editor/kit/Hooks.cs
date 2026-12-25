namespace HeroKit;
public abstract class KitPower : PowerModel
{
    public readonly string Key;
    N D => Kit.Items[Key];
    protected KitPower(string key) => Key = key;
    public override PowerType Type => D.B("debuff") ? PowerType.Debuff : PowerType.Buff;
    public override PowerStackType StackType => D.B("single") ? PowerStackType.Single : PowerStackType.Counter;
    protected override IEnumerable<IHoverTip> ExtraHoverTips => D["rules"].List.SelectMany(r => Vars.Tips(r["do"])).Where(t => true);
    Task Go(string when, Ctx c = null, Creature target = null, CardModel card = null, int hurt = 0, string power = null) => Fire.Go(this, D, when, Owner, Amount, c, target, card, hurt, power, Flash);
    async Task Fade(bool start)
    {
        var how = D.S("fade"); if (how == "" || (D.S("fadeAt") == "start") != start || Owner == null || !Owner.IsAlive) return;
        int left = how == "half" ? Amount / 2 : how == "all" ? 0 : Amount - 1; if (left <= 0) await PowerCmd.Remove(this); else await PowerCmd.ModifyAmount(new MegaCrit.Sts2.Core.GameActions.Multiplayer.ThrowingPlayerChoiceContext(), this, left - Amount, null, null, true);
    }
    public override async Task AfterSideTurnStartLate(CombatSide side, IReadOnlyList<Creature> who, ICombatState s) { if (who.Contains(Owner)) await Fade(true); }
    public override async Task AfterSideTurnEnd(Ctx c, CombatSide side, IEnumerable<Creature> who) { if (side != Owner.Side) await Go("roundEnd", c); else if (who.Contains(Owner)) await Fade(false); }
    public override Task AfterApplied(Creature giver, CardModel card) { Look.Form(Owner, Key, true); return Task.CompletedTask; }
    public override Task AfterRemoved(Creature old) { Look.Form(old, Key, false); return Task.CompletedTask; }
//POWER
}
public abstract class KitRelic : RelicModel
{
    public readonly string Key;
    N D => Kit.Items[Key];
    Creature Me => IsMutable ? Owner?.Creature : null;
    protected KitRelic(string key) => Key = key;
    public override RelicRarity Rarity => D.E("rarity", RelicRarity.Common);
    public override bool ShowCounter => D["rules"].List.Any(r => r.I("every") > 1);
    public override int DisplayAmount => Fire.Shown(this, D);
    protected override IEnumerable<IHoverTip> ExtraHoverTips => D["rules"].List.SelectMany(r => Vars.Tips(r["do"]));
    Task Go(string when, Ctx c = null, Creature target = null, CardModel card = null, int hurt = 0, string power = null) => Fire.Go(this, D, when, Me, 1, c, target, card, hurt, power, () => Flash(), InvokeDisplayAmountChanged);
    public override async Task AfterSideTurnEnd(Ctx c, CombatSide side, IEnumerable<Creature> who) { if (Me != null && side != Me.Side) await Go("roundEnd", c); }
    public override async Task AfterCombatVictory(CombatRoom room) { if (Me.IsAlive) await Go("victory"); }
    public override async Task AfterRestSiteHeal(Player p, bool copy) { if (p == Owner) await Go("rest"); }
    public override Task AfterObtained() => Go("pickup");
//RELIC
}
