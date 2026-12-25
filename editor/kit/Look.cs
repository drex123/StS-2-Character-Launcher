using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Audio;
using MegaCrit.Sts2.Core.Nodes.RestSite;
using MegaCrit.Sts2.Core.Nodes.Screens.CardLibrary;
using MegaCrit.Sts2.Core.Saves.Managers;
using MegaCrit.Sts2.Core.Unlocks;
namespace HeroKit;

/// <summary>Animations and effects of the hero. Decoration only: a fault here never reaches the fight.</summary>
public static class Look
{
    static readonly Dictionary<string, string> usual = new() { ["Attack"] = "attack", ["heavyAttack"] = "attack_heavy", ["Cast"] = "cast", ["PowerUp"] = "power", ["Hit"] = "hurt", ["Dead"] = "die", ["Victory"] = "power", ["Revive"] = "power" };
    static readonly HashSet<Creature> second = new();
    public static bool Second(Creature m) => m != null && m.Powers.Any(p => p is KitPower k && Kit.Items[k.Key].B("form"));
    static string Pick(string clip, bool b) => b && Kit.Clips.Contains(clip + "_b") ? clip + "_b" : Kit.Clips.Contains(clip) ? clip : null;

    public static CreatureAnimator Animator(MegaSprite sprite, Creature m, Func<Creature, bool> low)
    {
        var ctl = new CreatureAnimator(new AnimState("idle_loop", true), sprite); bool Low() => low(m);
        foreach (var b in Kit.Clips.Any(c => c.EndsWith("_b")) ? new[] { false, true } : new[] { false })
        {
            bool Match() => Second(m) == b;
            var idle = new AnimState(Pick("idle_loop", b) ?? "idle_loop", true); var weak = new AnimState(Pick("low_health_loop", b) ?? Pick("idle_loop", b), true);
            ctl.AddAnyState("Idle", idle, () => Match() && !Low()); ctl.AddAnyState("Idle", weak, () => Match() && Low());
            ctl.AddAnyState("Relaxed", new AnimState(Pick("relaxed_loop", b) ?? Pick("idle_loop", b), true), Match);
            if (Pick("die", b) is string die) ctl.AddAnyState("Dead", new AnimState(die), Match);
            var all = usual.Where(x => x.Key != "Dead").ToDictionary(x => x.Key, x => x.Value); foreach (var c in Kit.Clips) if (!c.EndsWith("_loop") && !c.EndsWith("_b")) all[Kit.Cue(c)] = c; // every own clip may be named in a card
            foreach (var (trigger, clip) in all)
                if (Pick(clip, b) is string name) { var a = new AnimState(name); a.AddNextState(idle, () => !Low()); a.AddNextState(weak, Low); ctl.AddAnyState(trigger, a, Match); }
        }
        return ctl;
    }
    static Node2D Body(Creature m) { var n = m == null ? null : NCombatRoom.Instance?.GetCreatureNodeIncludingDying(m); return n != null && n.IsInsideTree() && n.Visuals is Node2D v && v.IsInsideTree() ? v : null; }
    public static void Form(Creature m, string power, bool on)
    {
        if (!Kit.Items[power].B("form") || m?.Player == null || !Kit.Mine(m.Player)) return;
        Safe(() => { var n = NCombatRoom.Instance?.GetCreatureNodeIncludingDying(m); if (n == null) return; n.SetAnimationTrigger("Idle"); var clip = on ? "enter" : "exit"; if (Kit.Clips.Contains(clip)) n.SetAnimationTrigger(Kit.Cue(clip)); });
    }
    public static void Effect(Creature m, string list) => Safe(() => { if (Body(m) is Node2D h) foreach (var e in Fx.List(list)) Fx.Emit(h, e); });
    public static void Safe(Action a) { try { a(); } catch (Exception e) { GD.PushError("HeroKit look: " + e.Message); } }

    [HarmonyPatch(typeof(NCreature), "SetAnimationTrigger"), HeroOnly]
    static class On
    {
        static void Postfix(NCreature __instance, string trigger)
        {
            if (!Kit.Mine(__instance.Entity?.Player) || !__instance.IsInsideTree() || __instance.Visuals is not Node2D h || !h.IsInsideTree()) return;
            var clip = Pick(usual.TryGetValue(trigger, out var c) ? c : trigger.StartsWith(Kit.Id + ":") ? trigger.Substring(Kit.Id.Length + 1) : trigger, Second(__instance.Entity)); if (clip == null) return;
            Safe(() => { foreach (var e in Fx.List(clip)) Fx.Emit(h, e); });
            // attack, cast, select and death sounds are asked for by the game itself
            var voice = clip.EndsWith("_b") ? clip.Substring(0, clip.Length - 2) : clip; if (voice is not ("attack" or "cast" or "power" or "die") && Sound.Has(voice)) Sound.Play(voice);
        }
    }
    static void Swap(Node2D node, N at, float k, Vector2 pos)
    {
        foreach (var sp in node.GetChildren().OfType<Node2D>().Where(x => x.GetClass() == "SpineSprite").ToArray())
        {
            sp.Set("skeleton_data_res", ResourceLoader.Load("res://" + Kit.Id + "/spine/body.tres")); sp.Scale = Vector2.One * at.F("k", k); sp.Position = new Vector2(at.F("x", pos.X), at.F("y", pos.Y));
            new MegaSprite(sp).GetAnimationState().SetAnimation("relaxed_loop", true);
        }
    }
    [HarmonyPatch(typeof(NRestSiteCharacter), "_Ready"), HeroOnly]
    static class Camp { static void Prefix(NRestSiteCharacter __instance) { if (Kit.Mine(__instance.Player)) Swap(__instance, Kit.Hero["camp"], 1.18f, new Vector2(-122, 257)); } }
    [HarmonyPatch(typeof(NMerchantRoom), "AfterRoomIsLoaded"), HeroOnly]
    static class Shop
    {
        static void Postfix(NMerchantRoom __instance, List<Player> ____players)
        {
            for (int i = 0; i < __instance.PlayerVisuals.Count; i++) if (Kit.Mine(____players[i])) Swap(__instance.PlayerVisuals[i], Kit.Hero["shop"], .77f, Vector2.Zero);
        }
    }
    // the picture of the select screen may hold a living figure
    [HarmonyPatch, HeroOnly]
    static class Select
    {
        static IEnumerable<System.Reflection.MethodBase> TargetMethods() => new (string t, string m)[] { ("CharacterSelect.NCharacterSelectScreen", "SelectCharacter"), ("CharacterSelect.NCharacterSelectScreen", "DoRandomCharacterChange"), ("Blitz.NBlitzScreen", "SelectCharacter"), ("Blitz.NBlitzScreen", "DoRandomCharacterChange"), ("Dread.NDreadScreen", "SetSelectedCharacterVisuals"), ("CharacterSelect.NMultiplayerLoadGameScreen", "AfterMultiplayerStarted") }
            .Select(x => (System.Reflection.MethodBase)AccessTools.Method(AccessTools.TypeByName("MegaCrit.Sts2.Core.Nodes.Screens." + x.t), x.m)).Where(x => x != null);
        static void Postfix(Control ____bgContainer) { var box = ____bgContainer; Find(box); Callable.From(() => Find(box)).CallDeferred(); }
        static void Find(Control box) => Safe(() =>
        {
            if (box == null || !GodotObject.IsInstanceValid(box)) return;
            var bg = box.GetChildren().OfType<Control>().LastOrDefault(); if (bg == null || !bg.IsInsideTree() || !bg.SceneFilePath.EndsWith("char_select_bg_" + Kit.Hero.S("id").ToLowerInvariant() + ".tscn") || bg.HasMeta("herokit")) return;
            bg.SetMeta("herokit", true); if (bg.GetNodeOrNull<Node2D>("Figure") is not Node2D f) return;
            new MegaSprite(f).GetAnimationState().SetAnimation(Kit.Clips.Contains("select_loop") ? "select_loop" : "idle_loop", true);
            foreach (var e in Fx.List("select_loop")) Fx.Emit(f, e);
        });
    }
}

/// <summary>Effects drawn from data (fx.json). The editor's preview (fx.js) follows the same formulas.</summary>
public static class Fx
{
    static readonly Dictionary<string, Texture2D> cache = new(); static readonly Random rnd = new(); static Dictionary<string, N[]> lists;
    static Texture2D Tex(string n) { if (!cache.TryGetValue(n, out var t) || !GodotObject.IsInstanceValid(t)) cache[n] = t = ResourceLoader.Load<Texture2D>("res://" + Kit.Id + "/tex/fx_" + n + ".ctex"); return t; }
    public static N[] List(string clip)
    {
        if (lists == null) { lists = new(); var f = "res://" + Kit.Id + "/fx.json"; if (Godot.FileAccess.FileExists(f)) foreach (var (k, v) in new N(System.Text.Json.JsonDocument.Parse(Godot.FileAccess.GetFileAsString(f)).RootElement).Map) lists[k] = v.List.ToArray(); }
        return lists.TryGetValue(clip, out var l) ? l : Array.Empty<N>();
    }
    static float R(double a, double b) => (float)(a + (b - a) * rnd.NextDouble());
    static float Out(float k) => 1 - (1 - k) * (1 - k) * (1 - k); static float Hump(float k) => MathF.Sin(MathF.PI * k);
    static Color A(Color c, float a) => new(c.R, c.G, c.B, a);
    static float Any(N e, string k, string spread) => e.F(k) + R(-1, 1) * e.F(spread);
    static void Go(Node host, string art, float delay, float time, Action<Sprite2D, float, float> step, int frames = 1, bool back = false, bool add = false)
    {
        var s = new Sprite2D { Texture = Tex(art), Hframes = frames, Visible = false }; if (s.Texture == null) { s.Free(); return; } if (add) s.Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        float one = (float)frames / s.Texture.GetWidth(); host.AddChild(s); if (back) host.MoveChild(s, 0);
        var t = s.CreateTween(); t.TweenInterval(Math.Max(.001f, delay)); t.TweenCallback(Callable.From(() => s.Visible = true)); t.TweenMethod(Callable.From<float>(k => step(s, k, one)), 0f, 1f, time); t.TweenCallback(Callable.From(s.QueueFree));
    }
    static void Bat(Node h, float delay, float time, Func<float, Vector2> path, float size, bool back, float alpha)
    {
        int f = rnd.Next(4); float rate = R(14, 19); var last = path(0);
        Go(h, "death_bat", delay, time, (s, k, u) => { var p = path(k); s.Rotation = Math.Clamp((p.X - last.X) * .05f, -.5f, .5f); last = p; s.Position = p; s.Frame = (f + (int)(k * time * rate)) % 4; s.Scale = Vector2.One * u * size * Math.Min(1, .4f + k * 4); s.Modulate = new Color(.9f, .9f, .9f, alpha * Math.Min(1, k * 8) * Math.Min(1, (1 - k) * 3.5f)); }, 4, back);
    }
    public static void Emit(Node h, N e)
    {
        if (e.B("off") || R(0, 1) > e.F("p", 1)) return; int n = Math.Clamp(e.I("n", 1), 0, 80); var kind = e.S("k");
        for (int j = 0; j < n; j++)
        {
            int i = j; float delay = e.F("d") + R(0, 1) * e.F("dr") + e.F("gap") * i, time = Math.Max(.05f, Any(e, "t", "tr")), z = Math.Max(1, Any(e, "z", "zr")), a = e.F("a", 1), turn = e.F("turn"), flat = e.F("flat", 1); int bk = e.I("back"); bool back = bk == 1 || bk > 1 && i % bk == 0;
            var at = new Vector2(Any(e, "x", "w"), Any(e, "y", "h")); var go = new Vector2(Any(e, "dx", "dw"), Any(e, "dy", "dh")); var c = e.S("c") != "" ? new Color(e.S("c")) : kind == "mist" ? new Color(1, .55f, .6f) : new Color(1, 1, 1);
            switch (kind)
            {
                case "slash": { bool flip = e.F("flip") > 0; Go(h, "slash", delay, time, (s, k, u) => { s.Position = at + new Vector2(14 * k, 0); s.Rotation = turn; s.FlipV = flip; s.Scale = Vector2.One * u * z * (.94f + .12f * k); s.Frame = Math.Min(5, (int)(k * 6)); s.Modulate = A(c, a * Math.Min(1, (1 - k) * 4)); }, 6, back); break; }
                case "ring": Go(h, "ring", delay, e.F("t", .42f), (s, k, u) => { s.Position = at; s.Scale = new Vector2(1, .8f) * u * z * (.2f + .8f * Out(k)); s.Modulate = A(c, a * (1 - k)); }, 1, true); break;
                case "glow": Go(h, "glow", delay, time, (s, k, u) => { s.Position = at; s.Scale = Vector2.One * u * z * (.6f + .5f * Out(k)); s.Modulate = A(c, a * Hump(MathF.Sqrt(k))); }, 1, back, true); break;
                case "mist": { float f = flat < 1 ? rnd.Next(2) * MathF.PI : R(0, 6.28), tw = flat < 1 ? 0 : R(-.8, .8); Go(h, "death_mist", delay, time, (s, k, u) => { s.Position = at + go * Out(k); s.Rotation = f + tw * k; s.Scale = new Vector2(1, flat) * u * z * (.5f + .7f * Out(k)); s.Modulate = A(c, a * Math.Min(1, k * 8) * (1 - k)); }, 1, back); break; }
                case "drop": Go(h, "death_drop", delay, R(.34, .52), (s, k, u) => { float t = k * .45f; var w = new Vector2(go.X, go.Y + 1500 * t); s.Position = at + go * t + new Vector2(0, 750 * t * t); s.Rotation = w.Angle() - MathF.PI / 2; s.Scale = new Vector2(1, 1.35f) * u * z; s.Modulate = A(c, a * Math.Min(1, (1 - k) * 4)); }, 1, back); break;
                case "streak": { float l = R(90, 190); Go(h, "streak", delay, R(.16, .26), (s, k, u) => { s.Position = new Vector2(at.X - 70 + 110 * Out(k), at.Y); s.Scale = new Vector2(l * u, .22f); s.Modulate = A(c, a * (1 - k)); }, 1, true); break; }
                case "bat": Bat(h, delay, time, k => at + go * k + new Vector2(0, 30 * MathF.Sin(k * 9)), z, back, a); break;
                case "burst":
                    {
                        float w = e.F("w"), side = i % 2 == 0 ? 1 : -1; var p = new Vector2(e.F("x") + R(-w, w) * .6f, e.F("y") - R(30, Math.Max(31, e.F("h")))); var b = p + new Vector2(side * R(20, 120), R(-60, 50)); var q = p + new Vector2(side * R(120, 330), -R(40, 260));
                        Bat(h, delay + .012f * i, R(.55, .95), k => p * (1 - k) * (1 - k) + b * 2 * k * (1 - k) + q * k * k, z, i % 3 == 0, a); break;
                    }
                case "gather": { float a0 = R(0, 6.28), r0 = Any(e, "w", "h"); var o = new Vector2(e.F("x"), e.F("y")); Go(h, "death_drop", delay, time, (s, k, u) => { float g = a0 + k * 5.2f, r = r0 * (1 - k * k); s.Position = o + new Vector2(MathF.Cos(g) * r, MathF.Sin(g) * r * .7f); s.Rotation = g + MathF.PI; s.Scale = new Vector2(1, 1.5f) * u * z * (1 - .4f * k); s.Modulate = A(c, a * Math.Min(1, k * 6)); }, 1, back); break; }
                case "orbit": { float a0 = 6.28f * i / 7, sp = R(4.6, 6), r = Any(e, "w", "h"), x0 = e.F("x"), y0 = e.F("y") + R(-20, 20), up = e.F("dy"); Bat(h, delay, time, k => new Vector2(x0 + MathF.Cos(a0 + k * sp) * r * (1 - .25f * k), y0 + up * k + MathF.Sin(a0 + k * sp) * 16), z, back, a); break; }
                // an own picture: flies from x,y by dx,dy, grows by "grow", turns by "spin"; "cols" frames in a row
                case "image": { int cols = Math.Max(1, e.I("cols", 1)); float grow = e.F("grow", 1), spin = e.F("spin"); bool add = e.B("add"); Go(h, "own_" + e.S("img"), delay, time, (s, k, u) => { s.Position = at + go * k; s.Rotation = turn + spin * k; s.Frame = Math.Min(cols - 1, (int)(k * cols)); s.Scale = Vector2.One * u * z * (1 + (grow - 1) * Out(k)); s.Modulate = A(c, a * Math.Min(1, k * 8) * Math.Min(1, (1 - k) * 4)); }, cols, back, add); break; }
            }
        }
    }
}

/// <summary>Own sounds: 16-bit mono 44.1 kHz in the package. "attack" also finds attack1, attack2, attack3 and mixes them.</summary>
public static class Sound
{
    public static string Tag => "herokit-" + Kit.Id + ":";
    static readonly Dictionary<string, AudioStreamWav> cache = new(); static readonly Random rnd = new();
    static string Path(string n) => "res://" + Kit.Id + "/sfx/" + n + ".pcm";
    static string[] Set(string n) => new[] { n }.Concat(Enumerable.Range(1, 9).Select(i => n + i)).Where(x => Godot.FileAccess.FileExists(Path(x))).ToArray();
    public static bool Has(string n) => Set(n).Length > 0;
    public static void Play(string name, float volume = 1) => Look.Safe(() =>
    {
        if (name == "" || MegaCrit.Sts2.Core.TestSupport.TestMode.IsOn || MegaCrit.Sts2.Core.Helpers.NonInteractiveMode.IsActive || NGame.Instance == null) return;
        var set = Set(name); if (set.Length == 0) return; var n = set[rnd.Next(set.Length)];
        if (!cache.TryGetValue(n, out var s)) cache[n] = s = new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = 44100, Stereo = false, Data = Godot.FileAccess.GetFileAsBytes(Path(n)) };
        var p = new AudioStreamPlayer { Stream = s, Bus = "SFX", VolumeLinear = volume, PitchScale = (float)(.97 + .06 * rnd.NextDouble()) };
        NGame.Instance.AddChild(p); p.Connect(AudioStreamPlayer.SignalName.Finished, Callable.From(p.QueueFree)); p.Play();
    });
    [HarmonyPatch(typeof(NAudioManager), "PlayOneShot", new[] { typeof(string), typeof(Dictionary<string, float>), typeof(float) })]
    static class Own { static bool Prefix(string path, float volume) { if (path == null || !path.StartsWith(Tag)) return true; Play(path.Substring(Tag.Length), volume); return false; } }
    [HarmonyPatch(typeof(CharacterModel), "AttackSfx", MethodType.Getter), HeroOnly]
    static class Attack { static void Postfix(CharacterModel __instance, ref string __result) { if (Kit.Mine(__instance)) __result = Has("attack") ? Tag + "attack" : KitHero.Base.AttackSfx; } }
    [HarmonyPatch(typeof(CharacterModel), "PowerUpSfx", MethodType.Getter), HeroOnly]
    static class PowerUp { static void Postfix(CharacterModel __instance, ref string __result) { if (Kit.Mine(__instance) && Has("power")) __result = Tag + "power"; } }
    [HarmonyPatch(typeof(CharacterModel), "CastSfx", MethodType.Getter), HeroOnly]
    static class Cast { static void Postfix(CharacterModel __instance, ref string __result) { if (Kit.Mine(__instance)) __result = Has("cast") ? Tag + "cast" : KitHero.Base.CastSfx; } }
}

// ---- the game knows only its own heroes in these places ----
[HarmonyPatch(typeof(ModelDb), "AllCharacters", MethodType.Getter), HeroOnly]
static class AddHero { public static CharacterModel Hero => (CharacterModel)ModelDb.GetById<AbstractModel>(ModelDb.GetId(Kit.Types[Kit.Hero.S("cls")])); static void Postfix(ref IEnumerable<CharacterModel> __result) => __result = __result.Append(Hero); }
[HarmonyPatch(typeof(UnlockState), "Characters", MethodType.Getter), HeroOnly]
static class AllowHero { static void Postfix(ref IEnumerable<CharacterModel> __result) => __result = __result.Append(AddHero.Hero).Distinct(); }
[HarmonyPatch, HeroOnly]
static class SharedScenes
{
    static IEnumerable<System.Reflection.MethodBase> TargetMethods() => new[] { "EnergyCounterPath", "TrailPath", "MerchantAnimPath", "RestSiteAnimPath", "CharacterSelectTransitionPath", "ArmPointingTexturePath", "ArmRockTexturePath", "ArmPaperTexturePath", "ArmScissorsTexturePath" }.Select(n => (System.Reflection.MethodBase)AccessTools.PropertyGetter(typeof(CharacterModel), n)).Where(x => x != null);
    static void Postfix(CharacterModel __instance, ref string __result, System.Reflection.MethodBase __originalMethod)
    {
        if (!Kit.Mine(__instance) || ResourceLoader.Exists(__result)) return; bool room = __originalMethod.Name.Contains("Merchant") || __originalMethod.Name.Contains("RestSite");
        __result = __result.Replace(__instance.Id.Entry.ToLowerInvariant(), room ? "ironclad" : KitHero.Base.Id.Entry.ToLowerInvariant());
    }
}
[HarmonyPatch, HeroOnly]
static class NoEpochs
{
    static IEnumerable<System.Reflection.MethodBase> TargetMethods() => new[] { "CheckFifteenElitesDefeatedEpoch", "CheckFifteenBossesDefeatedEpoch", "ObtainCharUnlockEpoch" }.Select(n => (System.Reflection.MethodBase)AccessTools.Method(typeof(ProgressSaveManager), n));
    static bool Prefix(Player localPlayer) => !Kit.Mine(localPlayer);
}
[HarmonyPatch(typeof(NCardLibrary), "OnSubmenuOpened"), HeroOnly]
static class Library
{
    static void Prefix(NCardLibrary __instance, Dictionary<CharacterModel, NCardPoolFilter> ____cardPoolFilters, Dictionary<NCardPoolFilter, Func<CardModel, bool>> ____poolFilters, NCardPoolFilter ____ironcladFilter)
    {
        var hero = AddHero.Hero; if (____cardPoolFilters.ContainsKey(hero)) return;
        var f = (NCardPoolFilter)____ironcladFilter.Duplicate((int)(Node.DuplicateFlags.Groups | Node.DuplicateFlags.Scripts | Node.DuplicateFlags.UseInstantiation)); f.Name = Kit.Id + "Pool";
        var img = f.GetNode<Control>("Image"); img.Material = (Material)img.Material.Duplicate(); if (img is TextureRect t) t.Texture = ResourceLoader.Load<Texture2D>("res://" + Kit.Id + "/tex/icon.ctex");
        var row = ____ironcladFilter.GetParent(); row.AddChild(f); row.MoveChild(f, ____cardPoolFilters.Values.Max(x => x.GetIndex()) + 1); f.Loc = hero.Title;
        f.Connect(NCardPoolFilter.SignalName.Toggled, Callable.From<NCardPoolFilter>(x => AccessTools.Method(typeof(NCardLibrary), "UpdateCardPoolFilter").Invoke(__instance, new object[] { x })));
        ____poolFilters.Add(f, c => c.Pool is KitCardPool); ____cardPoolFilters.Add(hero, f);
    }
}

/// <summary>Lines of the Ancients and the Architect for this hero, found by their keys in the table "ancients".</summary>
[HarmonyPatch(typeof(MegaCrit.Sts2.Core.Entities.Ancients.AncientDialogueSet), "PopulateLocKeys"), HeroOnly]
static class Talk
{
    static void Prefix(MegaCrit.Sts2.Core.Entities.Ancients.AncientDialogueSet __instance, string ancientEntry)
    {
        var me = Kit.Hero.S("id"); if (__instance.CharacterDialogues.ContainsKey(me)) return;
        bool Has(int i, int j, string r) => LocString.Exists("ancients", $"{ancientEntry}.talk.{me}.{i}-{j}{r}.ancient") || LocString.Exists("ancients", $"{ancientEntry}.talk.{me}.{i}-{j}{r}.char");
        var voice = __instance.AgnosticDialogues.FirstOrDefault()?.Lines[0].GetSfxOrFallbackPath() ?? ""; var all = new List<MegaCrit.Sts2.Core.Entities.Ancients.AncientDialogue>();
        for (int i = 0; ; i++)
        {
            var r = Has(i, 0, "r") ? "r" : ""; int n = 0; while (Has(i, n, r)) n++; if (n == 0) break;
            all.Add(new MegaCrit.Sts2.Core.Entities.Ancients.AncientDialogue(Enumerable.Range(0, n).Select(j => LocString.Exists("ancients", $"{ancientEntry}.talk.{me}.{i}-{j}{r}.ancient") ? voice : "").ToArray()) { VisitIndex = i, EndAttackers = ancientEntry == "THE_ARCHITECT" ? MegaCrit.Sts2.Core.Entities.Ancients.ArchitectAttackers.Both : MegaCrit.Sts2.Core.Entities.Ancients.ArchitectAttackers.None });
        }
        if (all.Count > 0) __instance.CharacterDialogues[me] = all;
    }
}
