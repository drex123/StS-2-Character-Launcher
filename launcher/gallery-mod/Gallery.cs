using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using Dict = Godot.Collections.Dictionary;
using List = Godot.Collections.Array;

namespace LauncherGallery;

// Started by the launcher out of sight, twice at once: SlayTheSpire2.exe -- launcher-gallery <folder> <mod id> cards|clips
// "cards" needs no graphics card (--headless), "clips" draws the animations.
// Writes what the game itself shows about every modded character into <folder>/<CHARACTER ID>, then closes the game.
// Without that argument the mod does nothing. No run is started and nothing is saved.
[HarmonyPatch(typeof(NMainMenu), "_Ready")]
static class Export
{
    static bool _ran;
    static string _dir, _only = "", _part = "";
    static readonly Dictionary<string, string> _icons = new();

    static void Postfix()
    {
        var args = OS.GetCmdlineUserArgs(); int i = Array.IndexOf(args, "launcher-gallery");
        if (_ran || i < 0 || i + 1 >= args.Length) return;
        _ran = true; _dir = args[i + 1]; if (i + 2 < args.Length) _only = args[i + 2]; if (i + 3 < args.Length) _part = args[i + 3]; _ = Go();
    }
    static void Log(string s) => GD.Print("GALLERY ", s);
    static async Task Frame() => await NGame.Instance.ToSignal(NGame.Instance.GetTree(), SceneTree.SignalName.ProcessFrame);

    static async Task Go()
    {
        try
        {
            for (int i = 0; i < 20; i++) await Frame();
            var own = typeof(CharacterModel).Assembly;
            foreach (var hero in ModelDb.AllCharacters.Where(c => c.GetType().Assembly != own && (_only == "" || c.GetType().Assembly.GetName().Name == _only)).ToArray())
                try { await Hero(hero); Log("done " + hero.Id.Entry); }
                catch (Exception e) { Log("FAILED " + hero.Id.Entry + " " + e); }
            File.WriteAllText(Path.Combine(_dir, "finished.txt"), "ok");
            Log("FINISHED");
        }
        catch (Exception e) { Log("FAILED " + e); }
        NGame.Instance.GetTree().Quit();
    }

    static async Task Hero(CharacterModel hero)
    {
        var dir = Path.Combine(_dir, hero.Id.Entry); if (Directory.Exists(dir)) Directory.Delete(dir, true);
        foreach (var d in new[] { "cards", "items", "icons", "anim" }) Directory.CreateDirectory(Path.Combine(dir, d));
        _icons.Clear();
        var o = new Dict
        {
            ["format"] = 1, ["id"] = hero.Id.Entry, ["mod"] = hero.GetType().Assembly.GetName().Name,
            ["name"] = Text(hero.Title.GetFormattedText()), ["description"] = Text(new MegaCrit.Sts2.Core.Localization.LocString("characters", hero.CharacterSelectDesc).GetFormattedText()),
            ["hp"] = hero.StartingHp, ["gold"] = hero.StartingGold, ["energy"] = hero.MaxEnergy, ["color"] = "#" + hero.NameColor.ToHtml(false),
        };
        var deck = new List();
        foreach (var g in hero.StartingDeck.GroupBy(c => c.Id.Entry)) deck.Add(new Dict { ["id"] = g.Key, ["count"] = g.Count() });
        o["deck"] = deck;
        if (_part == "clips") { o["clips"] = await Clips(hero, dir); File.WriteAllText(Path.Combine(dir, "gallery.json"), Json.Stringify(o, " ")); return; }
        var first = new List(); foreach (var r in hero.StartingRelics) first.Add(r.Id.Entry); o["start_relics"] = first;

        var cards = new List();
        foreach (var c in hero.CardPool.AllCards)
        {
            try { cards.Add(Card(c, dir)); } catch (Exception e) { Log("card " + c.Id.Entry + " " + e.Message); }
            await Frame();
        }
        o["cards"] = cards;
        var relics = new List();
        foreach (var r in hero.RelicPool.AllRelics)
            try
            {
                var f = "items/" + r.Id.Entry.ToLowerInvariant() + ".png"; Save(r.BigIcon ?? r.Icon, Path.Combine(dir, f), 192);
                relics.Add(new Dict { ["id"] = r.Id.Entry, ["name"] = Text(r.Title.GetFormattedText()), ["rarity"] = r.Rarity.ToString(), ["text"] = Text(r.DynamicDescription.GetFormattedText()), ["flavor"] = Text(r.Flavor.GetFormattedText()), ["img"] = f, ["tips"] = Tips(r.HoverTipsExcludingRelic) });
            }
            catch (Exception e) { Log("relic " + r.Id.Entry + " " + e.Message); }
        o["relics"] = relics;
        var potions = new List();
        foreach (var r in hero.PotionPool.AllPotions)
            try
            {
                var f = "items/" + r.Id.Entry.ToLowerInvariant() + ".png"; Save(r.Image, Path.Combine(dir, f), 192);
                potions.Add(new Dict { ["id"] = r.Id.Entry, ["name"] = Text(r.Title.GetFormattedText()), ["rarity"] = r.Rarity.ToString(), ["text"] = Text(r.DynamicDescription.GetFormattedText()), ["img"] = f, ["tips"] = Tips(r.ExtraHoverTips) });
            }
            catch (Exception e) { Log("potion " + r.Id.Entry + " " + e.Message); }
        o["potions"] = potions;
        if (_part == "cards") o["clips"] = new List(); else try { o["clips"] = await Clips(hero, dir); } catch (Exception e) { Log("clips " + e); o["clips"] = new List(); }
        Icon("res://images/packed/sprite_fonts/star_icon.png");
        var icons = new Dict();
        foreach (var path in _icons.Keys.ToArray())
            try { var f = "icons/" + _icons[path]; Save(ResourceLoader.Load<Texture2D>(path), Path.Combine(dir, f), 64); icons[path] = f; } catch (Exception e) { Log("icon " + path + " " + e.Message); }
        o["icons"] = icons;
        File.WriteAllText(Path.Combine(dir, "gallery.json"), Json.Stringify(o, " "));
    }

    // Custom prices are exposed by the card models, independently of the vanilla star cost.
    static int Price(CardModel card, string property)
    {
        try
        {
            var p = card.GetType().GetProperty(property);
            if (p?.PropertyType == typeof(int)) return (int)p.GetValue(card);
        }
        catch (Exception ex) { Log(card.Id + " " + property + " " + ex.Message); }
        return 0;
    }
    static Dict Card(CardModel c, string dir)
    {
        var u = c.ToMutable(); bool can = u.IsUpgradable;
        if (can) { u.UpgradeInternal(); u.FinalizeUpgradeInternal(); }
        var f = "cards/" + c.Id.Entry.ToLowerInvariant() + ".jpg"; Save(c.Portrait, Path.Combine(dir, f), 640);
        var kw = new List(); foreach (var k in c.Keywords) kw.Add(k.ToString());
        return new Dict
        {
            ["id"] = c.Id.Entry, ["name"] = Text(c.Title), ["type"] = c.Type.ToString(), ["rarity"] = c.Rarity.ToString(), ["target"] = c.TargetType.ToString(),
            ["mp"] = c.MultiplayerConstraint == CardMultiplayerConstraint.MultiplayerOnly, ["keywords"] = kw, ["can_upgrade"] = can,
            ["chains"] = Price(c, "ChainCost"), ["chains_up"] = Price(u, "ChainCost"),
            ["steam"] = Price(c, "SteamCost"), ["steam_up"] = Price(u, "SteamCost"),
            ["ammo"] = Price(c, "AmmoCost"), ["ammo_up"] = Price(u, "AmmoCost"),
            ["cost"] = Cost(c), ["cost_up"] = Cost(u), ["star"] = Star(c), ["star_up"] = Star(u),
            ["text"] = Text(c.GetDescriptionForPile(PileType.None)), ["text_up"] = Text(u.GetDescriptionForPile(PileType.None)),
            ["img"] = f, ["tips"] = Tips(c.HoverTips), ["tips_up"] = Tips(u.HoverTips),
        };
    }
    static string Cost(CardModel c) => c.EnergyCost.CostsX ? "X" : c.EnergyCost.Canonical < 0 ? "" : c.EnergyCost.GetWithModifiers(CostModifiers.None).ToString();
    static string Star(CardModel c) => c.HasStarCostX ? "X" : c.CurrentStarCost < 0 ? "" : c.CurrentStarCost.ToString();

    static List Tips(IEnumerable<IHoverTip> tips)
    {
        var l = new List();
        foreach (var t in tips)
            if (t is HoverTip h && !string.IsNullOrEmpty(h.Title)) l.Add(new Dict { ["title"] = Text(h.Title), ["text"] = Text(h.Description) });
            else if (t is CardHoverTip k) l.Add(new Dict { ["title"] = Text(k.Card.Title), ["text"] = Text(k.Card.GetDescriptionForPile(PileType.None)) });
        return l;
    }
    static string Text(string s)
    {
        s ??= "";
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(s, @"\[img[^\]]*\]([^\[]+)\[/img\]")) Icon(m.Groups[1].Value);
        return s;
    }
    static void Icon(string path)
    {
        if (!_icons.ContainsKey(path)) _icons[path] = _icons.Count + "_" + path.GetFile().GetBaseName() + ".png";
    }
    static void Save(Texture2D t, string file, int max)
    {
        if (t == null) return;
        using var im = t.GetImage(); if (im.IsCompressed()) im.Decompress(); if (im.HasMipmaps()) im.ClearMipmaps(); im.Convert(Image.Format.Rgba8);
        double k = Math.Min(1, max / (double)Math.Max(im.GetWidth(), im.GetHeight()));
        if (k < 1) im.Resize((int)(im.GetWidth() * k), (int)(im.GetHeight() * k), Image.Interpolation.Lanczos);
        if (file.EndsWith(".jpg")) { im.Convert(Image.Format.Rgb8); im.SaveJpg(file, .88f); } else im.SavePng(file);
    }

    // ---------- animations ----------
    const int W = 1500, H = 1000, Fps = 30, MaxCell = 620;
    static async Task<List> Clips(CharacterModel hero, string dir)
    {
        var list = new List(); var root = NGame.Instance.GetTree().Root;
        var view = new SubViewport { Size = new Vector2I(W, H), TransparentBg = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always, Disable3D = true };
        root.AddChild(view);
        try
        {
            var v = hero.CreateVisuals(); v.Position = new Vector2(W / 2f, H * .86f); view.AddChild(v); for (int i = 0; i < 4; i++) await Frame();
            if (!v.HasSpineAnimation) { Log("no spine animation"); return list; }
            var body = v.SpineBody; var names = body.GetSkeleton().GetData().GetAnimationNames().ToArray(); Log("animations " + string.Join(" ", names));
            var state = body.GetAnimationState(); state.SetTimeScale(0);
            // one scale for everything: the idle pose becomes about 520 pixels high
            state.SetAnimation("idle_loop", true); for (int i = 0; i < 4; i++) await Frame();
            var shot = await Shot(view); var used = shot.GetUsedRect(); shot.Dispose(); float k = used.Size.Y > 0 ? 520f / used.Size.Y : 1; v.Scale *= Mathf.Clamp(k, .3f, 3f); Log("scale " + k);
            foreach (var n in names.Where(Wanted).Take(24))
            {
                state.SetAnimation(n, true); var e = state.GetCurrent(0); if (e == null) continue; e.SetMixDuration(0);
                float len = Mathf.Min(e.GetAnimationEnd(), 5f); if (len <= .05f) continue; bool loop = n.Contains("loop");
                int count = Math.Max(2, (int)Math.Round(len * Fps)); var frames = new List<Image>(); Rect2I all = default;
                for (int i = 0; i < count; i++)
                {
                    e.SetTrackTime(loop ? len * i / count : len * i / (count - 1) * .999f); await Frame();
                    var im = await Shot(view); var r = im.GetUsedRect(); if (r.Size.X > 0) all = all.Size.X == 0 ? r : all.Merge(r); frames.Add(im);
                }
                if (all.Size.X == 0) { frames.ForEach(f => f.Dispose()); continue; }
                all = all.Grow(2).Intersection(new Rect2I(0, 0, W, H)); int cols = Math.Max(1, Math.Min(count, 8000 / all.Size.X));
                using var sheet = Image.CreateEmpty(all.Size.X * cols, all.Size.Y * ((count + cols - 1) / cols), false, Image.Format.Rgba8);
                for (int i = 0; i < count; i++) { sheet.BlitRect(frames[i], all, new Vector2I(i % cols * all.Size.X, i / cols * all.Size.Y)); frames[i].Dispose(); }
                var file = "anim/" + n + ".png"; sheet.SavePng(Path.Combine(dir, file));
                // x, y: where the ground point under the hero is inside a frame
                list.Add(new Dict { ["name"] = n, ["file"] = file, ["fps"] = count / len, ["count"] = count, ["cols"] = cols, ["w"] = all.Size.X, ["h"] = all.Size.Y, ["x"] = W / 2 - all.Position.X, ["y"] = (int)(H * .86f) - all.Position.Y, ["loop"] = loop });
                Log($"clip {n} {count} frames {all.Size}");
            }
        }
        finally { view.QueueFree(); }
        return list;
    }
    static bool Wanted(string n)
    {
        if (n.StartsWith("_") || n.Contains("low_health") || n.Contains("relaxed") || n.Contains("select") || n.Contains("overgrowth") || n.Contains("hive") || n.Contains("glory")) return false;
        return !n.Contains("loop") || n.StartsWith("idle");
    }
    static async Task<Image> Shot(SubViewport v)
    {
        await NGame.Instance.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var im = v.GetTexture().GetImage(); if (im.GetFormat() != Image.Format.Rgba8) im.Convert(Image.Format.Rgba8); return im;
    }
}
