using System.IO;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using Dict = Godot.Collections.Dictionary;
using List = Godot.Collections.Array;
namespace HeroKit;

/// <summary>SlayTheSpire2.exe -- herokit-export folder: writes cards, relics, powers, potions and heroes as the game knows them, then closes the game. No run is started and nothing is saved.</summary>
[HarmonyPatch(typeof(NMainMenu), "_Ready")]
static class Export
{
    static bool ran; static string dir;
    static async Task Frame() => await NGame.Instance.ToSignal(NGame.Instance.GetTree(), SceneTree.SignalName.ProcessFrame);
    static void Postfix() { var a = OS.GetCmdlineUserArgs(); int i = Array.IndexOf(a, "herokit-export"); if (ran || i < 0 || i + 1 >= a.Length || !Kit.Data.B("export")) return; ran = true; dir = a[i + 1]; _ = Go(); }
    static string Raw(string table, string key) { try { return LocString.Exists(table, key) ? new LocString(table, key).GetRawText() : ""; } catch { return ""; } }
    static string Safe(Func<string> f) { try { return f() ?? ""; } catch { return ""; } }
    static string From(AbstractModel m) { var a = m.GetType().Assembly; return a == typeof(CardModel).Assembly ? "" : a.GetName().Name; }
    // The game keeps small pictures in compressed sheets, and Godot cannot cut a piece out of a compressed one.
    static readonly Dictionary<ulong, Image> sheets = new();
    static Image Picture(Texture2D t)
    {
        if (t is not AtlasTexture a || a.Atlas == null) return t.GetImage(); var id = a.Atlas.GetInstanceId();
        if (!sheets.TryGetValue(id, out var s)) { if (sheets.Count > 5) { foreach (var x in sheets.Values) x.Dispose(); sheets.Clear(); } s = Picture(a.Atlas); if (s == null) return null; if (s.IsCompressed()) s.Decompress(); if (s.HasMipmaps()) s.ClearMipmaps(); s.Convert(Image.Format.Rgba8); sheets[id] = s; }
        var r = a.Region; var m = a.Margin; var cut = s.GetRegion(new Rect2I((int)r.Position.X, (int)r.Position.Y, (int)r.Size.X, (int)r.Size.Y)); if (m.Size == Vector2.Zero) return cut;
        var o = Image.CreateEmpty((int)(r.Size.X + m.Size.X), (int)(r.Size.Y + m.Size.Y), false, Image.Format.Rgba8); o.BlitRect(cut, new Rect2I(0, 0, cut.GetWidth(), cut.GetHeight()), new Vector2I((int)m.Position.X, (int)m.Position.Y)); cut.Dispose(); return o;
    }
    static void Save(Texture2D t, string file, int max)
    {
        if (t == null) return; using var im = Picture(t); if (im == null) return; if (im.IsCompressed()) im.Decompress(); if (im.HasMipmaps()) im.ClearMipmaps(); im.Convert(Image.Format.Rgba8);
        double k = Math.Min(1, max / (double)Math.Max(im.GetWidth(), im.GetHeight())); if (k < 1) im.Resize((int)(im.GetWidth() * k), (int)(im.GetHeight() * k), Image.Interpolation.Lanczos);
        if (file.EndsWith(".jpg")) { im.Convert(Image.Format.Rgb8); im.SaveJpg(file, .86f); } else im.SavePng(file);
    }
    static Dict Vars(DynamicVarSet a, DynamicVarSet b = null) { var o = new Dict(); foreach (var v in a.Values) { var l = new List { (double)v.BaseValue }; if (b != null && b.TryGetValue(v.Name, out var u) && u.BaseValue != v.BaseValue) l.Add((double)u.BaseValue); o[v.Name] = l; } return o; }
    static List Words(IEnumerable<CardKeyword> k) { var l = new List(); foreach (var x in k.Where(x => x != CardKeyword.None)) l.Add(x.ToString()); return l; }

    public static Task Into(string folder) { ran = true; dir = folder; return Go(); }
    static async Task Go()
    {
        try
        {
            for (int i = 0; i < 20; i++) await Frame(); foreach (var d in new[] { "cards", "items" }) Directory.CreateDirectory(Path.Combine(dir, d));
            var heroes = new List(); var cards = new List(); var relics = new List(); var potions = new List(); var powers = new List(); var orbs = new List();
            var whoseCards = new Dictionary<ModelId, string>(); var whoseRelics = new Dictionary<ModelId, string>(); var whosePotions = new Dictionary<ModelId, string>();
            foreach (var c in ModelDb.AllCharacters.ToArray())
            {
                var id = c.Id.Entry; foreach (var x in c.CardPool.AllCards) whoseCards[x.Id] = id; foreach (var x in c.RelicPool.AllRelics) whoseRelics[x.Id] = id; foreach (var x in c.PotionPool.AllPotions) whosePotions[x.Id] = id;
                var deck = new List(); foreach (var g in c.StartingDeck.GroupBy(x => x.Id.Entry)) deck.Add(new Dict { ["id"] = g.Key, ["n"] = g.Count() }); var first = new List(); foreach (var r in c.StartingRelics) first.Add(r.Id.Entry);
                try { Save(c.CharacterSelectIcon, Path.Combine(dir, "items", "hero_" + id + ".png"), 200); } catch { }
                heroes.Add(new Dict { ["id"] = id, ["mod"] = From(c), ["name"] = Safe(() => c.Title.GetFormattedText()), ["description"] = Raw("characters", c.CharacterSelectDesc), ["hp"] = c.StartingHp, ["gold"] = c.StartingGold, ["energy"] = c.MaxEnergy, ["orbs"] = c.BaseOrbSlotCount, ["color"] = "#" + c.NameColor.ToHtml(false), ["deck"] = deck, ["relics"] = first, ["img"] = "items/hero_" + id + ".png" });
            }
            int n = 0;
            foreach (var c in ModelDb.AllCards.ToArray())
                try
                {
                    var u = c.ToMutable(); bool can = u.IsUpgradable; if (can) { u.UpgradeInternal(); u.FinalizeUpgradeInternal(); }
                    var f = "cards/" + c.Id.Entry + ".jpg"; Save(c.Portrait, Path.Combine(dir, f), 420);
                    var o = new Dict { ["id"] = c.Id.Entry, ["mod"] = From(c), ["hero"] = whoseCards.GetValueOrDefault(c.Id, ""), ["pool"] = Safe(() => c.Pool.Title), ["name"] = Raw("cards", c.Id.Entry + ".title"), ["raw"] = Raw("cards", c.Id.Entry + ".description"), ["type"] = c.Type.ToString(), ["rarity"] = c.Rarity.ToString(), ["target"] = c.TargetType.ToString(), ["mp"] = c.MultiplayerConstraint == CardMultiplayerConstraint.MultiplayerOnly, ["kw"] = Words(c.Keywords), ["kwUp"] = Words(u.Keywords), ["can"] = can, ["x"] = c.EnergyCost.CostsX, ["cost"] = c.EnergyCost.Canonical, ["costUp"] = u.EnergyCost.GetWithModifiers(CostModifiers.None), ["starX"] = c.HasStarCostX, ["star"] = c.CurrentStarCost, ["starUp"] = u.CurrentStarCost, ["vars"] = Vars(c.DynamicVars, u.DynamicVars), ["text"] = Safe(() => c.GetDescriptionForPile(PileType.None)), ["textUp"] = Safe(() => u.GetDescriptionForPile(PileType.None)), ["img"] = f };
                    cards.Add(o); if (++n % 6 == 0) await Frame();
                }
                catch (Exception e) { Kit.Log("export card " + c.Id.Entry + " " + e.Message); }
            foreach (var r in ModelDb.AllRelics.ToArray())
                try { var f = "items/r_" + r.Id.Entry + ".png"; Save(r.BigIcon ?? r.Icon, Path.Combine(dir, f), 160); relics.Add(new Dict { ["id"] = r.Id.Entry, ["mod"] = From(r), ["hero"] = whoseRelics.GetValueOrDefault(r.Id, ""), ["name"] = Raw("relics", r.Id.Entry + ".title"), ["raw"] = Raw("relics", r.Id.Entry + ".description"), ["flavor"] = Raw("relics", r.Id.Entry + ".flavor"), ["rarity"] = r.Rarity.ToString(), ["vars"] = Vars(r.DynamicVars), ["text"] = Safe(() => r.DynamicDescription.GetFormattedText()), ["img"] = f }); if (++n % 6 == 0) await Frame(); }
                catch (Exception e) { Kit.Log("export relic " + r.Id.Entry + " " + e.Message); }
            foreach (var r in ModelDb.AllPotions.ToArray())
                try { var f = "items/p_" + r.Id.Entry + ".png"; Save(r.Image, Path.Combine(dir, f), 160); potions.Add(new Dict { ["id"] = r.Id.Entry, ["mod"] = From(r), ["hero"] = whosePotions.GetValueOrDefault(r.Id, ""), ["name"] = Raw("potions", r.Id.Entry + ".title"), ["raw"] = Raw("potions", r.Id.Entry + ".description"), ["rarity"] = r.Rarity.ToString(), ["vars"] = Vars(r.DynamicVars), ["text"] = Safe(() => r.DynamicDescription.GetFormattedText()), ["img"] = f }); if (++n % 6 == 0) await Frame(); }
                catch (Exception e) { Kit.Log("export potion " + r.Id.Entry + " " + e.Message); }
            foreach (var r in ModelDb.All.OfType<PowerModel>().ToArray())
                try { var name = Raw("powers", r.Id.Entry + ".title"); if (name == "") continue; var f = "items/w_" + r.Id.Entry + ".png"; if (ResourceLoader.Exists(r.IconPath)) Save(r.Icon, Path.Combine(dir, f), 96); else f = ""; powers.Add(new Dict { ["id"] = r.Id.Entry, ["mod"] = From(r), ["name"] = name, ["raw"] = Raw("powers", r.Id.Entry + ".description"), ["smart"] = Raw("powers", r.Id.Entry + ".smartDescription"), ["debuff"] = r.Type == PowerType.Debuff, ["single"] = r.StackType == PowerStackType.Single, ["vars"] = Vars(r.DynamicVars), ["img"] = f }); if (++n % 8 == 0) await Frame(); }
                catch (Exception e) { Kit.Log("export power " + r.Id.Entry + " " + e.Message); }
            foreach (var r in ModelDb.Orbs) orbs.Add(new Dict { ["id"] = r.Id.Entry, ["name"] = Raw("orbs", r.Id.Entry + ".title") });
            File.WriteAllText(Path.Combine(dir, "game.json"), Json.Stringify(new Dict { ["format"] = 1, ["heroes"] = heroes, ["cards"] = cards, ["relics"] = relics, ["potions"] = potions, ["powers"] = powers, ["orbs"] = orbs }));
            Kit.Log("export finished");
        }
        catch (Exception e) { Kit.Log("EXPORT FAILED " + e); }
        NGame.Instance.GetTree().Quit();
    }
}
