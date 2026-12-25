using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
namespace HeroKit;

/// <summary>Who acts, on whom and because of what.</summary>
public class Env
{
    public Ctx C; public Player P; public Creature Me, Target; public CardModel Card; public CardPlay Play; public AbstractModel Src; public DynamicVarSet Vars;
    public int Amount, Hurt; public bool Up, Killed;
    public ICombatState Fight => Me.CombatState;
    public PlayerCombatState S => P?.PlayerCombatState;
    public static Env For(CardModel c) => new() { C = new ThrowingPlayerChoiceContext(), P = c.Owner, Me = c.Owner.Creature, Card = c, Src = c, Vars = c.DynamicVars, Up = c.IsUpgraded };
    public Creature[] Foes => Fight == null ? Array.Empty<Creature>() : Me.Player != null || Me.Side == CombatSide.Player ? Fight.HittableEnemies.ToArray() : Fight.PlayerCreatures.Where(x => x.IsAlive).ToArray();
    public Creature Random() { var f = Foes; return f.Length == 0 ? null : f.Length == 1 || P == null ? f[0] : P.RunState.Rng.CombatTargets.NextItem(f); }
    public Creature[] To(string who) => who switch
    {
        "self" => new[] { Me }, "all" => Foes, "random" => Random() is Creature r ? new[] { r } : Array.Empty<Creature>(),
        "team" => Fight.PlayerCreatures.Where(x => x.IsAlive && x.Player != null).ToArray(), "everyone" => Foes.Append(Me).ToArray(),
        _ => Target != null && Target.IsAlive ? new[] { Target } : Card != null && Card.TargetType == TargetType.AnyEnemy || Target != null ? Array.Empty<Creature>() : To(Card?.TargetType == TargetType.AllEnemies ? "all" : "random")
    };
}

public static class Acts
{
    public static int Has(Creature c, string power) => c == null ? 0 : c.Powers.Where(p => p.Id.Entry == power).Sum(p => p.Amount);
    /// <summary>what a number is multiplied by</summary>
    public static int Count(N a, Env e)
    {
        var s = e.S;
        return a.S("per") switch
        {
            "" => 1, "amount" => e.Amount, "hurt" => e.Hurt,
            "energyX" => e.Card?.ResolveEnergyXValue() ?? 0, "starsX" => e.Card?.ResolveStarXValue() ?? 0,
            "hand" => s?.Hand.Cards.Count(x => x != e.Card) ?? 0, "handAttacks" => s?.Hand.Cards.Count(x => x != e.Card && x.Type == CardType.Attack) ?? 0, "handSkills" => s?.Hand.Cards.Count(x => x != e.Card && x.Type == CardType.Skill) ?? 0,
            "drawPile" => s?.DrawPile.Cards.Count ?? 0, "discardPile" => s?.DiscardPile.Cards.Count ?? 0, "exhaustPile" => s?.ExhaustPile.Cards.Count ?? 0,
            "energy" => s?.Energy ?? 0, "stars" => s?.Stars ?? 0, "enemies" => e.Foes.Length, "block" => e.Me.Block, "targetBlock" => e.Target?.Block ?? 0,
            "lostHp" => e.Me.MaxHp - e.Me.CurrentHp, "targetLostHp" => e.Target == null ? 0 : e.Target.MaxHp - e.Target.CurrentHp,
            "cards" => Played(e, null), "attacks" => Played(e, CardType.Attack), "skills" => Played(e, CardType.Skill),
            "myPower" => Has(e.Me, a.S("perPower")), "targetPower" => Has(e.Target, a.S("perPower")), "allPower" => e.Foes.Sum(x => Has(x, a.S("perPower"))),
            "debuffs" => e.Target?.Powers.Count(p => p.Type == PowerType.Debuff) ?? 0, "turn" => e.Fight?.RoundNumber ?? 0, _ => 1
        };
    }
    static int Played(Env e, CardType? t) => CombatManager.Instance.History.CardPlaysFinished.Count(x => x.CardPlay.Card.Owner == e.P && (t == null || x.CardPlay.Card.Type == t) && x.HappenedThisTurn(e.Fight));
    public static decimal Val(N a, Env e, string key = "n", string name = "var")
    {
        decimal v = e.Vars != null && a.S(name) is string n && n != "" && e.Vars.TryGetValue(n, out var d) ? d.BaseValue : a.V(key, e.Up);
        if (key != "n") return v;
        var k = Count(a, e); if (a.I("perEach", 1) > 1) k /= a.I("perEach", 1);
        return a.Is("plus") ? a.V("plus", e.Up) + v * k : v * k;
    }
    public static bool Check(N q, Env e)
    {
        if (!q.Exists) return true; int n = q.I("n"); var who = q.S("who") == "target" ? e.Target : e.Me;
        bool r = q.S("is") switch
        {
            "power" => Has(who, q.S("power")) >= Math.Max(1, n), "anyPower" => e.Foes.Any(x => Has(x, q.S("power")) >= Math.Max(1, n)),
            "hpBelow" => who != null && who.CurrentHp * 100 < who.MaxHp * n, "hpAbove" => who != null && who.CurrentHp * 100 >= who.MaxHp * n, "block" => who != null && who.Block >= Math.Max(1, n),
            "killed" => e.Killed, "hand" => (e.S?.Hand.Cards.Count(x => x != e.Card) ?? 0) >= n, "handEmpty" => (e.S?.Hand.Cards.Count(x => x != e.Card) ?? 1) == 0,
            "stars" => (e.S?.Stars ?? 0) >= n, "energy" => (e.S?.Energy ?? 0) >= n, "cards" => Played(e, null) >= n, "attacks" => Played(e, CardType.Attack) >= n, "skills" => Played(e, CardType.Skill) >= n,
            "firstCard" => Played(e, null) == 0, "turn" => (e.Fight?.RoundNumber ?? 0) >= n, "enemyAttacks" => (e.Target != null ? new[] { e.Target } : e.Foes).Any(x => x.Monster?.IntendsToAttack ?? false),
            "upgraded" => e.Up, "chance" => e.P != null && e.P.RunState.Rng.CombatTargets.NextInt(100) < n, "enemies" => e.Foes.Length >= n, "amount" => e.Amount >= n, _ => true
        };
        return q.B("not") ? !r : r;
    }
    public static async Task Run(N acts, Env e)
    {
        foreach (var a in acts.List)
        {
            if (e.Me == null || !e.Me.IsAlive && e.Src is not RelicModel) return;
            if (e.Fight != null && CombatManager.Instance.IsOverOrEnding && a.S("do") is not ("heal" or "gold" or "maxHp" or "if" or "repeat")) continue;
            await Do(a, e);
        }
    }
    static LocString Ask(string s) => new("card_selection", s);
    static async Task<CardModel[]> Pick(N a, Env e, CardPile from, string prompt, Func<CardModel, bool> ok = null)
    {
        int n = (int)Val(a, e); var all = from.Cards.Where(x => x != e.Card && (ok == null || ok(x))).ToArray(); if (n <= 0 || all.Length == 0) return Array.Empty<CardModel>();
        switch (a.S("how", "choose"))
        {
            case "all": return all;
            case "top": return all.Take(n).ToArray();
            case "random": return all.OrderBy(_ => e.P.RunState.Rng.CombatCardSelection.NextInt(1000000)).Take(n).ToArray();
        }
        var prefs = new CardSelectorPrefs(Ask(prompt), Math.Min(n, all.Length));
        var got = from.Type == PileType.Hand ? await CardSelectCmd.FromHand(e.C, e.P, prefs, x => all.Contains(x), e.Src) : await CardSelectCmd.FromCombatPile(e.C, from, e.P, prefs, x => all.Contains(x));
        return got.Where(x => x != null).ToArray();
    }
    static CardPile Pile(Env e, string n) => n switch { "draw" => e.S.DrawPile, "discard" => e.S.DiscardPile, "exhaust" => e.S.ExhaustPile, _ => e.S.Hand };
    static PileType PileOf(string n) => n switch { "draw" => PileType.Draw, "discard" => PileType.Discard, "exhaust" => PileType.Exhaust, _ => PileType.Hand };

    static async Task Do(N a, Env e)
    {
        string what = a.S("do"); bool player = e.P?.PlayerCombatState != null;
        switch (what)
        {
            case "damage": await Hit(a, e); break;
            case "block": foreach (var t in e.To(a.S("to", "self"))) await CreatureCmd.GainBlock(t, Val(a, e), a.B("pure") || e.Card == null ? ValueProp.Unpowered : ValueProp.Move, e.Play); break;
            case "power":
                if (Kit.Find<PowerModel>(a.S("power")) is PowerModel p) { var n = Val(a, e); if (n != 0) foreach (var t in e.To(a.S("to", "target"))) if (t.IsAlive) await PowerCmd.Apply(e.C, p.ToMutable(), t, n, e.Me, e.Card); }
                break;
            case "losePower":
                foreach (var t in e.To(a.S("to", "self"))) foreach (var x in t.Powers.Where(x => a.S("power") == "" ? x.Type == PowerType.Debuff : x.Id.Entry == a.S("power")).ToArray())
                { int n = (int)Val(a, e); if (n <= 0 || n >= x.Amount) await PowerCmd.Remove(x); else await PowerCmd.ModifyAmount(e.C, x, -n, e.Me, e.Card); }
                break;
            case "heal": foreach (var t in e.To(a.S("to", "self"))) if (Val(a, e) > 0) await CreatureCmd.Heal(t, Val(a, e)); break;
            case "loseHp": if (Val(a, e) > 0) foreach (var t in e.To(a.S("to", "self"))) await CreatureCmd.Damage(e.C, t, Val(a, e), ValueProp.Unblockable | ValueProp.Unpowered | ValueProp.Move, e.Me, e.Card, e.Play); break;
            case "maxHp": if (Val(a, e) is decimal m && m > 0) await CreatureCmd.GainMaxHp(e.Me, m); else if (m < 0) await CreatureCmd.LoseMaxHp(e.C, e.Me, -m, e.Card); break;
            case "loseBlock": foreach (var t in e.To(a.S("to", "target"))) await CreatureCmd.LoseBlock(e.C, t, Val(a, e) > 0 ? Val(a, e) : t.Block, e.Me); break;
            case "stun": foreach (var t in e.To(a.S("to", "target"))) if (t.Monster != null) await CreatureCmd.Stun(t); break;
            case "gold": if (e.P != null) { if (Val(a, e) > 0) await PlayerCmd.GainGold(Val(a, e), e.P); else if (Val(a, e) < 0) await PlayerCmd.LoseGold(-Val(a, e), e.P); } break;
            case "if": await Run(Check(a["cond"], e) ? a["then"] : a["else"], e); break;
            case "repeat": for (int i = 0, n = Math.Min(50, (int)Val(a, e)); i < n; i++) await Run(a["body"], e); break;
            case "wait": await Cmd.CustomScaledWait(a.F("time", .2f) * .5f, a.F("time", .2f)); break;
            case "anim": await CreatureCmd.TriggerAnim(e.Me, Kit.Cue(a.S("clip", "Cast")), a.F("time")); break;
            case "fx": Look.Effect(e.Me, a.S("clip")); break;
            case "sound": Sound.Play(a.S("clip")); break;
            case "vfx": foreach (var t in e.To(a.S("to", "target"))) VfxCmd.PlayOnCreatureCenter(t, a.S("clip")); break;
            default: if (player) await DoPlayer(what, a, e); break;
        }
    }
    static async Task DoPlayer(string what, N a, Env e)
    {
        int n = (int)Val(a, e);
        switch (what)
        {
            case "draw": if (n > 0) await CardPileCmd.Draw(e.C, n, e.P); break;
            case "energy": if (n > 0) await PlayerCmd.GainEnergy(n, e.P); else if (n < 0) await PlayerCmd.LoseEnergy(-n, e.P); break;
            case "stars": if (n > 0) await PlayerCmd.GainStars(n, e.P); else if (n < 0) await PlayerCmd.LoseStars(-n, e.P); break;
            case "discard": await CardCmd.Discard(e.C, await Pick(a, e, e.S.Hand, "TO_DISCARD")); break;
            case "exhaust": foreach (var c in await Pick(a, e, Pile(e, a.S("from", "hand")), "TO_EXHAUST")) await CardCmd.Exhaust(e.C, c); break;
            case "upgrade": foreach (var c in await Pick(a, e, Pile(e, a.S("from", "hand")), "TO_UPGRADE", x => x.IsUpgradable)) CardCmd.Upgrade(c); break;
            case "move": foreach (var c in await Pick(a, e, Pile(e, a.S("from", "discard")), "HEROKIT_PICK")) await CardPileCmd.Add(c, PileOf(a.S("pile", "hand"))); break;
            case "free": foreach (var c in await Pick(a, e, e.S.Hand, "HEROKIT_PICK", x => x.EnergyCost.GetWithModifiers(CostModifiers.All) > 0)) c.EnergyCost.SetThisTurn(0); break;
            case "retain": foreach (var c in await Pick(a, e, e.S.Hand, "HEROKIT_PICK")) CardCmd.ApplySingleTurnRetain(c); break;
            case "addCard":
                if (Kit.Find<CardModel>(a.S("card")) is CardModel k) await Give(Enumerable.Range(0, Math.Clamp(n, 0, 10)).Select(_ => { var c = e.Fight.CreateCard(k, e.P); if (a.B("plus1")) CardCmd.Upgrade(c); if (a.B("free")) c.EnergyCost.SetThisCombat(0); return c; }).ToArray(), a, e);
                break;
            case "randomCard":
                var pool = e.P.Character.CardPool.GetUnlockedCards(e.P.UnlockState, e.P.RunState.CardMultiplayerConstraint).Where(x => a.S("type") == "" || x.Type.ToString() == a.S("type"));
                var made = CardFactory.GetDistinctForCombat(e.P, pool, Math.Clamp(n, 0, 10), e.P.RunState.Rng.CombatCardGeneration).ToArray(); foreach (var c in made) if (a.B("free")) c.EnergyCost.SetThisTurn(0);
                await Give(made, a, e); break;
            case "copy": if (e.Card != null) await Give(Enumerable.Range(0, Math.Clamp(n, 0, 10)).Select(_ => e.Card.CreateClone()).ToArray(), a, e); break;
            case "playTop": await CardPileCmd.AutoPlayFromDrawPile(e.C, e.P, n, CardPilePosition.Top, a.B("burn")); break;
            case "orb": if (Kit.Find<OrbModel>(a.S("orb")) is OrbModel o) for (int i = 0; i < Math.Min(10, n); i++) await OrbCmd.Channel(e.C, o.ToMutable(), e.P); break;
            case "evoke": for (int i = 0; i < Math.Min(10, n); i++) await OrbCmd.EvokeNext(e.C, e.P); break;
            case "orbSlots": if (n > 0) await OrbCmd.AddSlots(e.P, n); else if (n < 0) OrbCmd.RemoveSlots(e.P, -n); break;
            case "summon": await OstyCmd.Summon(e.C, e.P, n, e.Src); break;
            case "forge": await ForgeCmd.Forge(n, e.P, e.Src); break;
            case "potion": if (Kit.Find<PotionModel>(a.S("potion")) is PotionModel q) await PotionCmd.TryToProcure(q.ToMutable(), e.P); break;
            case "endTurn": PlayerCmd.EndTurn(e.P, false); break;
            default: Kit.Log("unknown block " + what); break;
        }
    }
    static async Task Give(CardModel[] cards, N a, Env e)
    {
        var pile = PileOf(a.S("pile", "hand")); var r = await CardPileCmd.AddGeneratedCardsToCombat(cards, pile, e.P, pile == PileType.Draw ? CardPilePosition.Random : CardPilePosition.Bottom);
        if (pile != PileType.Hand) CardCmd.PreviewCardPileAdd(r);
    }
    static async Task Hit(N a, Env e)
    {
        decimal n = Val(a, e); int times = a.Is("times") ? (int)Val(a, e, "times", "timesVar") : 1; if (a.S("timesPer") != "") times *= Count(new N(Wrap(a.S("timesPer"), a.S("perPower"))), e); times = Math.Clamp(times, 0, 60); if (times == 0) return;
        var to = a.S("to", "target");
        if (e.Card != null && e.Play != null && !a.B("pure"))
        {
            var cmd = DamageCmd.Attack(n).WithHitCount(times).FromCard(e.Card, e.Play);
            if (to == "all" || to == "target" && e.Card.TargetType == TargetType.AllEnemies) cmd.TargetingAllOpponents(e.Fight); else if (to == "random" || e.Target == null) cmd.TargetingRandomOpponents(e.Fight); else { if (!e.Target.IsAlive) return; cmd.Targeting(e.Target); }
            if (a.S("anim") != "") cmd.WithAttackerAnim(Kit.Cue(a.S("anim")), a.F("delay", .25f)); if (a.S("sound") != "") cmd.WithAttackerFx(null, Sound.Tag + a.S("sound"));
            await cmd.WithHitFx(a.S("hit", "vfx/vfx_attack_slash")).Execute(e.C);
            var all = cmd.Results.SelectMany(r => r).ToArray(); e.Killed = all.Any(r => r.WasTargetKilled); e.Hurt = all.Sum(r => r.UnblockedDamage); return;
        }
        e.Hurt = 0; e.Killed = false;
        for (int i = 0; i < times; i++) foreach (var t in e.To(to))
        {
            if (a.S("hit") != "") VfxCmd.PlayOnCreatureCenter(t, a.S("hit"));
            var r = await CreatureCmd.Damage(e.C, t, n, a.B("pierce") ? ValueProp.Unblockable | ValueProp.Unpowered : ValueProp.Unpowered, e.Me, e.Card, e.Play); e.Hurt += r.Sum(x => x.UnblockedDamage); e.Killed |= r.Any(x => x.WasTargetKilled);
        }
    }
    static System.Text.Json.JsonElement Wrap(string per, string power) => System.Text.Json.JsonSerializer.SerializeToElement(new Dictionary<string, string> { ["per"] = per, ["perPower"] = power });
}

/// <summary>Rules of powers and relics: when something happens, do the blocks.</summary>
public static class Fire
{
    public class Mem { public object Fight; public int Round = -1; public readonly Dictionary<int, int> Turn = new(), Combat = new(), Total = new(); public readonly HashSet<int> Busy = new(); }
    static readonly ConditionalWeakTable<AbstractModel, Mem> mem = new();
    public static Mem Of(AbstractModel m) => mem.GetValue(m, _ => new Mem());
    static bool Side(string when) => when is "turnStart" or "turnEnd" or "roundEnd" or "combatStart";
    public static async Task Go(AbstractModel src, N data, string when, Creature me, int amount, Ctx c = null, Creature target = null, CardModel card = null, int hurt = 0, string power = null, Action flash = null, Action count = null)
    {
        int i = -1;
        foreach (var r in data["rules"].List)
        {
            i++; if (r.S("when") != when || me == null) continue;
            if (card != null && r.S("type") != "" && card.Type.ToString() != r.S("type")) continue; if (power != null && r.S("power") != "" && r.S("power") != power) continue;
            if (r.B("mine") && me.CombatState != null && me.CombatState.CurrentSide != me.Side) continue;
            var m = Of(src); var fight = me.CombatState; int round = fight?.RoundNumber ?? 0;
            if (m.Fight != (object)fight) { m.Fight = fight; m.Turn.Clear(); m.Combat.Clear(); m.Round = round; } if (m.Round != round) { m.Round = round; m.Turn.Clear(); }
            if (m.Busy.Contains(i)) continue; // a rule never starts itself again
            var e = new Env { C = c ?? new ThrowingPlayerChoiceContext(), P = me.Player, Me = me, Target = target, Src = src, Amount = amount, Hurt = hurt };
            if (!Acts.Check(r["cond"], e)) continue;
            int every = r.I("every"); if (every > 1) { int k = m.Total[i] = m.Total.GetValueOrDefault(i) + 1; if (k < every) { count?.Invoke(); continue; } m.Total[i] = 0; count?.Invoke(); }
            if (r.I("perTurn") is int t && t > 0 && m.Turn.GetValueOrDefault(i) >= t || r.I("perCombat") is int q && q > 0 && m.Combat.GetValueOrDefault(i) >= q) continue;
            m.Turn[i] = m.Turn.GetValueOrDefault(i) + 1; m.Combat[i] = m.Combat.GetValueOrDefault(i) + 1;
            m.Busy.Add(i); try { flash?.Invoke(); await Acts.Run(r["do"], e); } finally { m.Busy.Remove(i); }
        }
    }
    public static int Shown(AbstractModel m, N data) { int i = -1; foreach (var r in data["rules"].List) { i++; if (r.I("every") > 1) return Of(m).Total.GetValueOrDefault(i); } return 0; }
    public static decimal Mod(AbstractModel src, N data, string what, bool mul, Creature me, int amount, CardModel card = null, string power = null, Creature target = null)
    {
        decimal o = mul ? 1 : 0;
        foreach (var r in data["mods"].List)
        {
            if (r.S("what") != what || (r.S("op") == "mul") != mul || card != null && r.S("type") != "" && card.Type.ToString() != r.S("type") || r.S("type") != "" && card == null || power != null && r.S("power") != "" && r.S("power") != power) continue;
            if (r["cond"].Exists && !Acts.Check(r["cond"], new Env { C = null, P = me.Player, Me = me, Target = target, Src = src, Amount = amount })) continue;
            var v = r.V("n", false) * (r.B("perAmount") ? amount : 1); if (mul) o *= Math.Max(0, 1 + v / 100m); else o += v;
        }
        return o;
    }
    public static bool Flag(N data, string what) => data["mods"].List.Any(r => r.S("what") == what);
}
