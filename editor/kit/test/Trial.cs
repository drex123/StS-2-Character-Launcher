using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
namespace HeroKit;
// Test build only (build.py test): SlayTheSpire2.exe -- herokit-check folder. Plays every card of the hero, uses relics and potions, then writes the export.
[HarmonyPatch(typeof(NMainMenu), "_Ready")]
static class Trial
{
    static bool ran, over; static int bad; static string dir;
    static void Postfix() { if (ran || !Kit.HasHero || !OS.GetCmdlineUserArgs().Contains("herokit-check")) return; ran = true; dir = OS.GetCmdlineUserArgs().Last(); _ = Go(); }
    static async Task Wait(double t) => await NGame.Instance.ToSignal(NGame.Instance.GetTree().CreateTimer(t), SceneTreeTimer.SignalName.Timeout);
    static void Bad(string s) { bad++; Kit.Log("BAD " + s); }
    static void Is(string what, object got, object want) { if (Equals(got, want)) Kit.Log("ok " + what + ": " + got); else Bad(what + ": " + got + " (want " + want + ")"); }
    static async Task Snap(string n) { var ts = Engine.TimeScale; Engine.TimeScale = 1; await Wait(.15); await NGame.Instance.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); using var im = NGame.Instance.GetViewport().GetTexture().GetImage(); im.SavePng(dir + "/" + n + ".png"); Engine.TimeScale = ts; }
    static async Task Go()
    {
        async Task Late() { await Wait(3000); Bad("too long"); }
        try { await Wait(1.5); await await Task.WhenAny(All(), Late()); } catch (Exception e) { Bad("FAILED " + e); }
        Engine.TimeScale = 1; Kit.Log("ALL bad=" + bad + (over ? "" : " NOT FINISHED"));
        try { await NGame.Instance.ReturnToMainMenu(); await Wait(1); } catch (Exception e) { Kit.Log("menu " + e.Message); }
        await Export.Into(dir + "/export");
    }
    static async Task All()
    {
        var h = AddHero.Hero; var txt = new System.Text.StringBuilder();
        foreach (var s in h.AssetPaths.Concat(h.AssetPathsCharacterSelect)) if (ResourceLoader.Load(s) == null) Bad("asset " + s);
        foreach (var c in Kit.Data["cards"].List.Select(x => Kit.Find<CardModel>(Entry(x.S("id"))))) { if (c.Portrait == null) Bad("portrait " + c.Id); var u = c.ToMutable(); u.UpgradeInternal(); u.FinalizeUpgradeInternal(); txt.AppendLine($"[{c.Title}] {c.GetDescriptionForPile(PileType.None).Replace("\n", " | ")}\n   + {u.GetDescriptionForPile(PileType.None).Replace("\n", " | ")}"); }
        foreach (var r in h.RelicPool.AllRelics) txt.AppendLine($"relic {r.Title.GetFormattedText()} : {r.DynamicDescription.GetFormattedText()} {r.Icon != null} {r.BigIcon != null}");
        foreach (var r in h.PotionPool.AllPotions) txt.AppendLine($"potion {r.Title.GetFormattedText()} : {r.DynamicDescription.GetFormattedText()} {r.Image != null}");
        System.IO.File.WriteAllText(dir + "/texts.txt", txt.ToString());
        if (Kit.Find<CardModel>("BASH") is CardModel bash) { var u = bash.ToMutable(); u.UpgradeInternal(); u.FinalizeUpgradeInternal(); Is("edited cost", bash.EnergyCost.Canonical, 1); Is("edited cost+", u.EnergyCost.GetWithModifiers(CostModifiers.None), 0); Is("edited damage", bash.DynamicVars["Damage"].BaseValue, 9m); Is("edited damage+", u.DynamicVars["Damage"].BaseValue, 12m); Is("edited name", bash.Title, "Гатило"); Is("edited hp", Kit.Find<CharacterModel>("IRONCLAD").StartingHp, 85); Is("new card in a foreign pool", Kit.Find<CharacterModel>("IRONCLAD").CardPool.AllCards.Any(x => x.Id.Entry == "HERO_EDITS_TIDE"), true); }
        var stack = NGame.Instance.MainMenu.SubmenuStack; var cs = stack.GetSubmenuType<NCharacterSelectScreen>(); cs.InitializeSingleplayer(); stack.Push(cs); await Wait(1.2);
        cs.FindChildren("*", "", true, false).OfType<NCharacterSelectButton>().First(b => b.Character is KitHero).Select(); await Wait(1.6); await Snap("select"); stack.Pop(); await Wait(.6);
        var p = Player.CreateForNewRun(h, UnlockState.all, 1);
        await NGame.Instance.StartNewSingleplayerRun(p, false, ActModel.GetDefaultList(), Array.Empty<ModifierModel>(), "HEROKIT", GameMode.Standard, false); await Wait(1);
        await RunManager.Instance.EnterRoomDebug(RoomType.Monster, showTransition: false); await Wait(3);
        var m = p.Creature; var st = m.CombatState; var pcs = p.PlayerCombatState; var c0 = new BlockingPlayerChoiceContext(); Is("hp", m.MaxHp, Kit.Hero.I("hp")); await Snap("fight");
        Kit.Log("start block " + m.Block + " powers " + string.Join(",", m.Powers.Select(x => x.Id.Entry + x.Amount)));
        foreach (var t in new[] { "Attack", "heavyAttack", "Cast", "PowerUp", "Hit" }) { NCombatRoom.Instance.GetCreatureNode(m).SetAnimationTrigger(t); await Wait(t == "heavyAttack" ? .55 : .3); await Snap("anim_" + t); await Wait(1); }
        Engine.TimeScale = 6; var sel = new MegaCrit.Sts2.Core.TestSupport.TestCardSelector();
        foreach (var up in new[] { false, true })
            foreach (var x in Kit.Data["cards"].List)
            {
                var model = Kit.Find<CardModel>(Entry(x.S("id"))); if (st.HittableEnemies.Count == 0) { Bad("no enemies left"); return; }
                foreach (var q in m.Powers.ToArray()) await PowerCmd.Remove(q);
                foreach (var q in st.HittableEnemies.ToArray()) { await CreatureCmd.SetMaxHp(q, 900); await CreatureCmd.SetCurrentHp(q, 900); foreach (var w in q.Powers.ToArray()) await PowerCmd.Remove(w); if (q.Block > 0) await CreatureCmd.LoseBlock(c0, q, q.Block, null); }
                await CreatureCmd.SetCurrentHp(m, 50); if (m.Block > 0) await CreatureCmd.LoseBlock(c0, m, m.Block, null);
                foreach (var k in pcs.Hand.Cards.ToArray()) await CardPileCmd.Add(k, PileType.Discard); await CardPileCmd.Draw(c0, 4, p); if (pcs.Stars < 5) pcs.GainStars(5 - pcs.Stars); else if (pcs.Stars > 5) await PlayerCmd.LoseStars(pcs.Stars - 5, p);
                var card = st.CreateCard(model, p); if (up) CardCmd.Upgrade(card); await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, p); if (pcs.Energy > 0) pcs.LoseEnergy(pcs.Energy); pcs.GainEnergy(3);
                var foe = st.HittableEnemies.First(); int hp = st.HittableEnemies.Sum(q => q.CurrentHp); int hand = pcs.Hand.Cards.Count; sel.PrepareToSelect(new[] { 0 });
                using (RunManager.Instance.CardSelectorStack.UseSelector(p, sel))
                {
                    if (!card.TryManualPlay(card.TargetType == TargetType.AnyEnemy ? foe : null)) { card.CanPlay(out var why, out _); Bad("unplayable " + card.Id + " " + why); continue; }
                    int i = 0; for (; i < 100 && card.Pile?.Type is PileType.Hand or PileType.Play; i++) await Wait(.1); if (i >= 100) Bad("stuck " + card.Id); await Wait(.4);
                }
                int dmg = hp - st.HittableEnemies.Sum(q => q.CurrentHp); Kit.Log($"card {card.Id.Entry}{(up ? "+" : "")} dmg {dmg} hp {m.CurrentHp}/{m.MaxHp} block {m.Block} energy {pcs.Energy} stars {pcs.Stars} hand {hand - 1}>{pcs.Hand.Cards.Count} me [{string.Join(",", m.Powers.Select(q => q.Id.Entry + q.Amount))}] foe [{string.Join(",", foe.Powers.Select(q => q.Id.Entry + q.Amount))}] pile {card.Pile?.Type}");
                foreach (var w in x["want"].Map)
                {
                    var v = new N[] { w.Item2.At(up ? 1 : 0) }[0].Num; decimal got = w.Item1 switch { "dmg" => dmg, "hp" => m.CurrentHp - 50, "block" => m.Block, "energy" => pcs.Energy, "stars" => pcs.Stars, "hand" => pcs.Hand.Cards.Count - (hand - 1), _ => w.Item1.StartsWith("foe:") ? Acts.Has(foe, w.Item1.Substring(4)) : Acts.Has(m, w.Item1) };
                    if (got != v) Bad($"{card.Id.Entry}{(up ? "+" : "")} {w.Item1} {got} (want {v})");
                }
                if (!m.IsAlive) { Bad("hero died"); return; }
            }
        foreach (var x in Kit.Data["potions"].List) { var q = Kit.Find<PotionModel>(Entry(x.S("id"))).ToMutable(); await PotionCmd.TryToProcure(q, p); q.EnqueueManualUse(m); await Wait(2); Kit.Log("potion " + q.Id.Entry + " me " + string.Join(",", m.Powers.Select(w => w.Id.Entry + w.Amount))); }
        foreach (var x in Kit.Data["relics"].List) await RelicCmd.Obtain(Kit.Find<RelicModel>(Entry(x.S("id"))).ToMutable(), p);
        foreach (var q in m.Powers.ToArray()) await PowerCmd.Remove(q);
        foreach (var x in Kit.Data["powers"].List) { if (Kit.Find<PowerModel>(Entry(x.S("id"))) is PowerModel q) await PowerCmd.Apply(c0, q.ToMutable(), x.B("debuff") ? st.HittableEnemies.First() : m, 2, m, null); await Wait(.6); if (x.B("form")) { Engine.TimeScale = 1; await Wait(1.2); Is("second look", Look.Second(m), true); await Snap("form"); Engine.TimeScale = 6; } }
        for (int r = 0; r < 2; r++)
        {
            int n = st.RoundNumber; await CreatureCmd.GainBlock(m, 300, ValueProp.Unpowered, null); PlayerCmd.EndTurn(p, false); for (int i = 0; i < 400 && (st.RoundNumber == n || st.CurrentSide != CombatSide.Player); i++) await Wait(.1); await Wait(2);
            Kit.Log($"round {st.RoundNumber} hp {m.CurrentHp} block {m.Block} energy {pcs.Energy} hand {pcs.Hand.Cards.Count} me [{string.Join(",", m.Powers.Select(q => q.Id.Entry + q.Amount))}] foe [{string.Join(",", st.HittableEnemies.First().Powers.Select(q => q.Id.Entry + q.Amount))}]"); if (st.RoundNumber == n) Bad("round stuck");
        }
        Engine.TimeScale = 1; foreach (var q in st.HittableEnemies.ToArray()) await CreatureCmd.Kill(q); await Wait(5); await Snap("reward");
        await RunManager.Instance.EnterRoomDebug(RoomType.RestSite, showTransition: false); await Wait(2); await Snap("camp");
        await RunManager.Instance.EnterRoomDebug(RoomType.Shop, showTransition: false); await Wait(2.5); await Snap("shop");
        await RunManager.Instance.EnterRoomDebug(RoomType.Monster, showTransition: false); await Wait(3); m = p.Creature; NCombatRoom.Instance.GetCreatureNode(m).StartDeathAnim(false); await Wait(.8); await Snap("die");
        over = true; Kit.Log("rooms done");
    }
    static string Entry(string cls) => MegaCrit.Sts2.Core.Helpers.StringHelper.Slugify(cls);
}
