# On temporary folders: installing and updating a character (the player's own look of the counters must survive), the Ukrainian translation in both ways.
# powershell -File launcher/test.ps1   (after dotnet build -c Release; the game must be closed; nothing real is touched)
$exe = Join-Path $PSScriptRoot 'bin\Release\net48\STS2-Launcher.exe'
$dir = Join-Path ([IO.Path]::GetTempPath()) ('sts2-launcher-build-' + [guid]::NewGuid().ToString('N')); [void](New-Item -ItemType Directory $dir); Copy-Item $exe $dir
[IO.File]::WriteAllText("$dir\test.cs", @'
using System; using System.IO; using System.IO.Compression; using System.Linq; using System.Collections.Generic; using Sts2Launcher;
public static class LookTest
{
    static string T; static int bad, n;
    static void Is(bool ok, string what) { n++; if (!ok) { bad++; Console.WriteLine("BAD  " + what); } }
    static string P(params string[] p) { return Path.Combine(new[] { T }.Concat(p).ToArray()); }
    static void Put(string f, string s) { Directory.CreateDirectory(Path.GetDirectoryName(f)); File.WriteAllText(f, s); }
    static string Tree(string d) { return !Directory.Exists(d) ? "-" : string.Join("|", Directory.GetFiles(d, "*", SearchOption.AllDirectories).OrderBy(x => x).Select(f => f.Substring(d.Length) + "=" + File.ReadAllText(f))); }
    static Hero Pack(string version, bool ownLook, bool spoil)
    {
        var d = P("pack"); if (Directory.Exists(d)) Directory.Delete(d, true);
        Put(P("pack", "Hero.json"), "{\"id\":\"Hero\",\"name\":\"Hero\",\"version\":\"" + version + "\"}"); Put(P("pack", "Hero.pck"), version);
        if (ownLook) Put(P("pack", "interface.hud"), "author");
        Directory.CreateDirectory(P("repo")); var z = P("repo", "h.zip"); File.Delete(z); ZipFile.CreateFromDirectory(d, z); var sum = Files.Hash(z);
        return new Hero { id = "Hero", name = "Hero", version = version, sha256 = spoil ? "00" : sum, size = new FileInfo(z).Length, parts = new List<string> { "h.zip" }, From = P("repo") };
    }
    static Launcher Fresh(string look, bool pics)
    {
        foreach (var x in new[] { "game", "saves" }) if (Directory.Exists(P(x))) Directory.Delete(P(x), true);
        Put(P("game", "SlayTheSpire2.exe"), ""); Put(P("game", "mods", "Hero", "Hero.json"), "{\"id\":\"Hero\",\"name\":\"Hero\",\"version\":\"1.0.0\"}");
        Put(P("game", "mods", "Hero", "Hero.pck"), "1.0.0"); Put(P("game", "mods", "Hero", "stale.txt"), "old"); Put(P("game", "mods_off", ".previous", "Hero", "Hero.pck"), "0.9");
        if (look != null) Put(P("game", "mods", "Hero", "interface.hud"), look);
        if (pics) { Put(P("game", "mods", "Hero", "interface", "u1.png"), "pic"); Put(P("game", "mods", "Hero", "interface", "note.txt"), "x"); }
        var l = new Launcher(); l.Set.Game = P("game"); l.Set.Saves = P("saves"); l.Set.Repos = new List<string> { P("repo") }; return l;
    }
    static bool Install(Launcher l, Hero h) { try { l.Install(h, (s, k) => { }).GetAwaiter().GetResult(); return true; } catch (Exception) { return false; } }
    static string Read(params string[] p) { var f = P(p); return File.Exists(f) ? File.ReadAllText(f) : null; }
    // ---------- the Ukrainian translation ----------
    static string U { get { return P("user"); } }
    static string Set0(string lang) { return "{\r\n  \"fps_limit\": 60,\r\n  \"language\": " + (lang == null ? "null" : "\"" + lang + "\"") + ",\r\n  \"x\": 1\r\n}"; }
    static string Lang() { return File.ReadAllText(P("user", "steam", "7", "settings.save")); }
    static void Texts(string version, string card, bool mod, bool spoil)
    {
        var d = P("ua"); if (Directory.Exists(d)) Directory.Delete(d, true); Put(P("ua", "texts", "cards.json"), card); Put(P("ua", "LICENSE.txt"), "cc");
        if (mod) { Put(P("ua", "mods", "UaFont", "UaFont.json"), "{\"id\":\"UaFont\",\"version\":\"1\"}"); Put(P("ua", "mods", "UaFont", "UaFont.dll"), version); }
        Directory.CreateDirectory(P("repo", "translation")); var z = P("repo", "translation", "ukrainian.zip"); File.Delete(z); ZipFile.CreateFromDirectory(d, z);
        Put(P("repo", "translation.json"), "{\"format\":1,\"version\":\"" + version + "\",\"game\":\"0.115.0\",\"file\":\"translation/ukrainian.zip\",\"sha256\":\"" + (spoil ? "00" : Files.Hash(z)) + "\",\"size\":1}");
    }
    static Launcher Begin(string lang) { var l = Fresh(null, false); if (Directory.Exists(U)) Directory.Delete(U, true); if (Directory.Exists(Path.Combine(Files.Data, "translation"))) Directory.Delete(Path.Combine(Files.Data, "translation"), true); Put(P("user", "steam", "7", "settings.save"), Set0(lang)); Put(P("game", "release_info.json"), "{\"version\":\"v0.115.0\"}"); l.Set.Saves = P("user", "steam"); l.Set.LauncherFrom = P("repo"); return l; }
    static bool Turn(Launcher l, string way, bool on) { try { l.Ukr.Turn(way, on, (s, k) => { }).GetAwaiter().GetResult(); return true; } catch (Exception e) { last = e; return false; } }
    static string Now() { return new Launcher0().Read(Lang()); }
    class Launcher0 { public string Read(string s) { return System.Text.RegularExpressions.Regex.Match(s, "\"language\": \"?(\\w+)").Groups[1].Value; } }
    static void Play(string lang) { Put(P("user", "steam", "7", "settings.save"), Set0(lang)); }
    static string Go(Launcher l, bool clean) { l.Ukr.Starting(clean); return Now(); }
    static Exception last;
    static bool Renew(Launcher l) { l.Ukr.Look().GetAwaiter().GetResult(); return l.Ukr.Update((s, k) => { }).GetAwaiter().GetResult(); }
    static bool Neat() { return !Directory.Exists(P("game", "mods_off", ".ukrainian")) && !Directory.Exists(P("user", ".ukrainian-launcher")); }
    static void Translation()
    {
        const string A = "{\"A\":\"Їжак\"}", B = "{\"A\":\"Їжак і ґава\"}"; string rus = P("user", "localization_override", "rus"), mod = P("game", "mods", "UkrainianLanguage"), cards = Path.Combine(rus, "cards.json"), font = P("game", "mods", "UaFont", "UaFont.dll");
        Texts("1.0.0", A, true, false);
        // every order of the two switches, both kinds of start
        foreach (var first in new[] { "mod", "replace" }) foreach (var off in new[] { "mod", "replace" })
        {
            var x = Begin("deu"); var second = first == "mod" ? "replace" : "mod"; var left = off == "mod" ? "replace" : "mod"; var t = "ua " + first + "+" + second + "-" + off + ": ";
            Is(Go(x, false) == "deu" && Go(x, true) == "deu", t + "nothing on, nothing changed");
            Is(Turn(x, first, true) && x.Ukr.Has(first) && !x.Ukr.Has(second) && Neat(), t + "one on " + last); Is(Go(x, false) == (first == "mod" ? "ukr" : "rus") && Go(x, true) == (first == "mod" ? "deu" : "rus") && Go(x, false) == (first == "mod" ? "ukr" : "rus"), t + "one: starts");
            var kept = Tree(first == "mod" ? mod : rus); Is(Turn(x, second, true) && x.Ukr.HasMod && x.Ukr.HasReplace && Tree(first == "mod" ? mod : rus) == kept && Neat(), t + "both on, the first is not touched"); Is(Go(x, true) == "rus" && Go(x, false) == "ukr" && Go(x, true) == "rus", t + "both: starts");
            kept = Tree(left == "mod" ? mod : rus); Is(Turn(x, off, false) && !x.Ukr.Has(off) && Tree(left == "mod" ? mod : rus) == kept && File.Exists(font) == (left == "replace"), t + "one off, the other is not touched"); Is(Go(x, false) == (left == "mod" ? "ukr" : "rus") && Go(x, true) == (left == "mod" ? "deu" : "rus"), t + "one left: starts");
            Is(Turn(x, left, false) && !x.Ukr.HasMod && !x.Ukr.HasReplace && Now() == "deu" && !Directory.Exists(mod) && !Directory.Exists(rus) && Neat(), t + "all off, the first language is back");
        }
        // the player's own choice in the game
        var l = Begin("eng"); Turn(l, "mod", true); Turn(l, "replace", true); Play("fra"); Is(Go(l, false) == "fra" && Go(l, true) == "fra" && l.Ukr.State() == "", "ua: own choice stays"); Is(Turn(l, "mod", false) && Now() == "fra", "ua: also when one goes off"); Is(Turn(l, "mod", true) && Now() == "ukr", "ua: a switch turned on brings Ukrainian");
        Play("eng"); Is(Go(l, false) == "eng", "ua: English picked in the game stays"); Play("ukr"); Is(Go(l, true) == "rus" && Go(l, false) == "ukr", "ua: Ukrainian picked again"); Turn(l, "replace", false); Is(Go(l, true) == "eng" && Go(l, false) == "ukr", "ua: English written by the launcher is no choice"); Go(l, true); Play("fra"); Is(Go(l, false) == "fra", "ua: a choice made in the clean game stays"); 
        l.Apply((s, k) => { }).GetAwaiter().GetResult(); Is(l.Ukr.HasMod && Directory.GetFiles(mod, "*.json").Length == 1 && File.ReadAllText(Path.Combine(mod, "texts.ua")).Contains("cards"), "ua: the mod stays through a start"); Is(Directory.GetFiles(Path.Combine(l.Backups, "settings")).Any(f => File.ReadAllText(f) == Set0("fra")), "ua: the former settings are kept");

        l = Begin("rus"); Put(cards, "{\"A\":\"Ёж\"}"); Is(!l.Ukr.HasReplace, "ua: Russian texts of the player are no translation"); Is(Turn(l, "replace", true) && File.ReadAllText(cards) == A, "ua: over own Russian texts"); Is(Turn(l, "mod", true) && File.ReadAllText(cards) == A && Turn(l, "replace", false) && File.ReadAllText(cards).Contains("Ёж"), "ua: own Russian texts are back, the mod is on"); Is(Go(l, true) == "rus" && Go(l, false) == "ukr" && Turn(l, "mod", false) && Now() == "rus" && File.ReadAllText(cards).Contains("Ёж"), "ua: own Russian language is back");
        l = Begin("rus"); Put(cards, B); Put(Path.Combine(rus, "own.json"), "{}"); Is(l.Ukr.HasReplace && !Renew(l) && l.Ukr.State() == "", "ua: a hand-made replacement is seen and not renewed"); Is(Turn(l, "mod", true) && File.ReadAllText(cards) == B && Go(l, true) == "rus" && Go(l, false) == "ukr", "ua: the mod beside it");
        Is(Turn(l, "replace", false) && !Directory.Exists(rus) && Directory.GetDirectories(U, "rus-ukrainian-*").Any(d => File.ReadAllText(Path.Combine(d, "cards.json")) == B && File.Exists(Path.Combine(d, "own.json"))), "ua: turned off, a copy is kept"); Is(!l.Ukr.Broken && Neat(), "ua: nothing unfinished after a hand-made one"); Is(Turn(l, "mod", false) && Now() == "eng", "ua: off after a hand-made one");
        l = Begin("rus"); Put(cards, B); Is(Turn(l, "replace", false) && !l.Ukr.HasReplace && !l.Ukr.Broken && Neat() && Now() == "eng", "ua: only a hand-made one, turned off"); l = Begin("rus"); Put(cards, B); Is(Turn(l, "replace", false) && Turn(l, "replace", true) && File.ReadAllText(cards) == A && Now() == "rus", "ua: and the launcher's own in its place");
        Texts("1.0.0", A, false, false); l = Begin("deu"); Is(Turn(l, "replace", true) && Turn(l, "mod", true) && Turn(l, "replace", false) && !l.Ukr.Broken && Go(l, true) == "deu" && Turn(l, "mod", false) && Now() == "deu" && !l.Ukr.Broken && Neat(), "ua: without extra mods " + last); Texts("1.0.0", A, true, false);

        // the font mod that was put in by hand
        string hand = P("game", "mods", "UkrainianType", "UkrainianType.dll"), aside = P("game", "mods_off", ".previous", "UkrainianType", "UkrainianType.dll"); Action byHand = () => { Put(cards, B); Put(hand, "hand"); Put(P("game", "mods", "UkrainianType", "UkrainianType.json"), "{\"id\":\"UkrainianType\",\"version\":\"1\"}"); };
        l = Begin("rus"); byHand(); Is(l.Ukr.HasReplace && l.Ukr.State() == "" && Turn(l, "mod", true) && File.Exists(hand) && File.ReadAllText(cards) == B, "ua: hand-made font stays while the mod goes on"); Is(Turn(l, "replace", false) && !File.Exists(hand) && File.ReadAllText(aside) == "hand" && Now() == "ukr", "ua: goes away with the replacement, a copy stays");
        Is(Turn(l, "replace", true) && !File.Exists(hand) && File.Exists(font) && File.ReadAllText(cards) == A && Go(l, true) == "rus" && Go(l, false) == "ukr", "ua: and our font comes with ours"); Is(File.Exists(Path.Combine(mod, "VatraSlab-LICENSE.txt")), "ua: font licence"); Is(!File.Exists(Path.Combine(mod, "RobotoSlab-LICENSE.txt")), "ua: no licence of the removed font");
        // the choice of the font
        Func<Launcher, string, bool> pick = (x, f) => { try { x.Ukr.PickFont(f, (s, k) => { }).GetAwaiter().GetResult(); return true; } catch (Exception e) { last = e; return false; } }; Func<bool> wrote = () => File.ReadAllText(P("user", "launcher-ukrainian.json")).Replace(" ", "").Contains("\"font\":\"vatra\"");
        l = Begin("eng"); Is(l.Ukr.Font == "vatra2" && !l.Ukr.CanPickFont && !pick(l, "vatra") && l.Ukr.Font == "vatra2" && Now() == "eng", "font: none to pick without the translation, v2 by default"); Is(Turn(l, "mod", true) && l.Ukr.CanPickFont && l.Ukr.Font == "vatra2" && File.ReadAllText(P("user", "launcher-ukrainian.json")).Contains("vatra2") && Turn(l, "mod", false) && Turn(l, "replace", true) && l.Ukr.Font == "vatra2", "font: v2 for a new player, both ways"); Is(pick(l, "vatra3") && l.Ukr.Font == "vatra3" && pick(l, "vatra") && l.Ukr.Font == "vatra" && wrote() && Turn(l, "replace", false) && Now() == "eng", "font: picked");
        Is(Turn(l, "mod", true) && wrote() && Turn(l, "replace", true) && wrote() && Turn(l, "mod", false) && Turn(l, "replace", false) && wrote() && Now() == "eng", "font: stays through every switch"); Is(Turn(l, "replace", true), "font: on"); Texts("1.0.5", A, true, false); Is(Renew(l) && l.Ukr.Mark("replace").version == "1.0.5" && l.Ukr.Font == "vatra", "font: stays through an update"); Texts("1.0.0", A, true, false); Is(pick(l, "vatra2") && l.Ukr.Font == "vatra2" && !wrote(), "font: and back"); Is(pick(l, "vatra2") && l.Ukr.Font == "vatra2" && !wrote() && Turn(l, "mod", true) && l.Ukr.Font == "vatra2" && new Launcher { Set = l.Set }.Ukr.Font == "vatra2" && pick(l, "junk") && l.Ukr.Font == "vatra2", "font: the second Vatra");
        foreach (var was in new[] { "\"roboto\"=vatra2", "null=vatra2", "\"\"=vatra", "\"vatra2\"=vatra2", "\"vatra3\"=vatra3", "\"junk\"=vatra2", "=vatra2" }) { var w = was.Split('='); l = Begin("eng"); Turn(l, "mod", true); Put(Path.Combine(mod, "RobotoSlab-LICENSE.txt"), "x"); Put(P("user", "launcher-ukrainian.json"), "{\"before\":\"eng\",\"wrote\":\"ukr\"" + (w[0] == "" ? "" : ",\"font\":" + w[0]) + "}"); Texts("1.0.6", A, true, false); Is(l.Ukr.Font == w[1] && Renew(l) && l.Ukr.Font == w[1] && !File.Exists(Path.Combine(mod, "RobotoSlab-LICENSE.txt")) && Now() == "ukr", "font: an older choice " + was + " " + last); Texts("1.0.0", A, true, false); }
        l = Begin("rus"); byHand(); Turn(l, "mod", true); Is(pick(l, "vatra") && l.Ukr.Font == "vatra" && !File.Exists(hand) && File.Exists(font) && l.Ukr.HasMod && l.Ukr.HasReplace && File.ReadAllText(cards) == A && Now() == "ukr" && Neat(), "font: ours in place of the hand-made one");
        l = Begin("rus"); byHand(); using (File.Open(hand, FileMode.Open, FileAccess.Read, FileShare.None)) Is(!Turn(l, "replace", false) && File.ReadAllText(cards) == B && !l.Ukr.Broken && Now() == "rus", "ua: a held font stops it, nothing changed");

        foreach (var way in new[] { "mod", "replace" })
        {
            var other = way == "mod" ? "replace" : "mod"; Func<string> all = () => Tree(P("game")) + Tree(P("user", "localization_override")) + Lang();
            Texts("1.0.0", A, true, false); l = Begin("eng"); Is(Turn(l, "mod", true) && Turn(l, "replace", true), "ua: both"); Play("fra"); Texts("1.1.0", B, true, false);
            Is(Renew(l) && l.Ukr.Mark("mod").version == "1.1.0" && l.Ukr.Mark("replace").version == "1.1.0" && Now() == "fra" && !Renew(l), "ua: both renewed once, language untouched"); Is(Turn(l, other, false), "ua: one left");
            Put(P("game", "release_info.json"), "{\"version\":\"v0.116.0\"}"); Is(l.Ukr.State().Contains("0.115.0") && l.Ukr.State().Contains("0.116.0"), "ua: tells about another game version"); var was = all();
            Texts("1.2.0", "{\"A\":", true, false); Is(!Renewed(l) && all() == was, "ua: broken texts change nothing"); Texts("1.3.0", A, true, true); Is(!Renewed(l) && !Turn(l, other, true) && all() == was, "ua: broken download changes nothing");
            Texts("1.4.0", A, true, false); var held = way == "mod" ? Path.Combine(mod, "texts.ua") : font;
            using (File.Open(held, FileMode.Open, FileAccess.Read, FileShare.None)) Is(!Turn(l, way, false) && !Renewed(l), "ua: a held file stops it"); Is(all() == was && !l.Ukr.Broken && Neat(), "ua: and all is as before, " + way);
            // cut short while turning this way on: nothing is there yet
            Turn(l, way, false); Play("eng"); Directory.CreateDirectory(P("game", "mods_off", ".ukrainian", "x")); Put(P("user", "launcher-ukrainian.json"), "{\"before\":\"eng\",\"wrote\":\"\",\"kept\":\"\",\"todo\":\"" + way + "=1\"}");
            Is(l.Ukr.Broken && l.Ukr.State().Contains("не завершилося") && Go(l, false) == "eng", "ua: a cut is noticed"); Is(Renew(l) && l.Ukr.Has(way) && !l.Ukr.Has(other) && !l.Ukr.Broken && Neat() && Now() == (way == "mod" ? "ukr" : "rus"), "ua: and finished"); Is(Turn(l, way, false) && Now() == "eng", "ua: off after that");
            Directory.Delete(P("repo", "translation"), true); File.Delete(P("repo", "translation.json")); var again = new Launcher(); again.Set.Game = l.Set.Game; again.Set.Saves = l.Set.Saves; again.Set.LauncherFrom = l.Set.LauncherFrom; Is(Turn(again, way, true) && again.Ukr.Has(way), "ua: works from the last download without a network");
        }
        l = Begin("eng"); Is(!Turn(l, "mod", true) && last.Message.Contains("немає в репозиторії") && !l.Ukr.HasMod, "ua: none published"); Texts("1.0.0", A, false, false); l = Begin(null); Is(Turn(l, "mod", true) && Now() == "ukr" && Turn(l, "mod", false) && Now() == "eng", "ua: a game without a chosen language");
    }
    static bool Renewed(Launcher l) { try { return Renew(l); } catch (Exception) { return false; } }
    public static int Main()
    {
        T = Path.Combine(Path.GetTempPath(), "sts2-launcher-test-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(T); Files.Data = P("data"); Directory.CreateDirectory(Files.Data);
        try
        {
            foreach (var look in new[] { "{\"format\":1}", "{broken", "" })
            {
                var l = Fresh(look, true); Is(Install(l, Pack("2.0.0", false, false)), "update works"); var m = P("game", "mods", "Hero");
                Is(Read("game", "mods", "Hero", "Hero.pck") == "2.0.0", "new version in place"); Is(Read("game", "mods", "Hero", "interface.hud") == look, "look kept: " + look);
                Is(Read("game", "mods", "Hero", "interface", "u1.png") == "pic", "picture kept"); Is(!File.Exists(Path.Combine(m, "stale.txt")) && !File.Exists(Path.Combine(m, "interface", "note.txt")), "old files gone");
                Is(Read("game", "mods_off", ".previous", "Hero", "interface.hud") == look && Read("game", "mods_off", ".previous", "Hero", "Hero.pck") == "1.0.0", "previous version whole");
                Is(Install(l, Pack("2.0.0", false, false)) && Read("game", "mods", "Hero", "interface.hud") == look && Read("game", "mods", "Hero", "interface", "u1.png") == "pic", "reinstall keeps it");
                l.Turn(l.Installed().Single(), false); Is(Read("game", "mods_off", "Hero", "interface.hud") == look, "off"); 
                Is(Install(l, Pack("3.0.0", false, false)) && Read("game", "mods", "Hero", "interface.hud") == look, "update of a switched off one");
                l.Turn(l.Installed().Single(), false); l.Turn(l.Installed().Single(), true); Is(Read("game", "mods", "Hero", "interface.hud") == look && Read("game", "mods", "Hero", "interface", "u1.png") == "pic", "off and on");
                l.Remove(Pack("3.0.0", false, false)); Is(!Directory.Exists(m) && Read("game", "mods_off", ".previous", "Hero-interface", "interface.hud") == look && Read("game", "mods_off", ".previous", "Hero-interface", "interface", "u1.png") == "pic", "removed, a copy stays");
                Is(l.Installed().Count == 0, "the copy is not taken for a mod");
            }
            var a = Fresh(null, false); Is(Install(a, Pack("2.0.0", false, false)) && !File.Exists(P("game", "mods", "Hero", "interface.hud")) && !Directory.Exists(P("game", "mods", "Hero", "interface")), "no look, none made");
            a = Fresh("mine", false); Is(Install(a, Pack("2.0.0", true, false)) && Read("game", "mods", "Hero", "interface.hud") == "author", "a look inside the mod wins");
            a = Fresh("mine", true); var was = Tree(P("game")); Is(!Install(a, Pack("2.0.0", false, true)) && Tree(P("game")) == was, "damaged download changes nothing");
            using (File.Open(P("game", "mods", "Hero", "interface", "u1.png"), FileMode.Open, FileAccess.Read, FileShare.None)) Is(!Install(a, Pack("2.0.0", false, false)), "locked picture stops the update"); Is(Tree(P("game")) == was, "locked picture: nothing changed");
            Directory.Move(P("game", "mods", "Hero"), P("game", "mods", "Other")); Put(P("game", "mods", "Hero", "x.txt"), "x"); was = Tree(P("game", "mods")); Is(!Install(a, Pack("2.0.0", false, false)) && Tree(P("game", "mods")) == was, "failure at the last step brings the old version back");
            Translation();
        }
        finally { Directory.Delete(T, true); }
        Console.WriteLine((bad == 0 ? "OK " : "FAILED " + bad + " of ") + n + " checks"); return bad;
    }
}
'@)
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /out:$dir\test.exe /r:$dir\STS2-Launcher.exe "/lib:$env:windir\Microsoft.NET\Framework64\v4.0.30319\WPF" /r:PresentationCore.dll /r:PresentationFramework.dll /r:WindowsBase.dll /r:System.Xaml.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll $dir\test.cs
$code = 1; if (Test-Path "$dir\test.exe") { & "$dir\test.exe"; $code = $LASTEXITCODE }
Remove-Item -Recurse -Force $dir; exit $code
