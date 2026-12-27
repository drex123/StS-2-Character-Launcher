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
    static bool Pick(Launcher l, string way) { try { l.Ukr.Choose(way, (s, k) => { }).GetAwaiter().GetResult(); return true; } catch (Exception e) { last = e; return false; } }
    static Exception last;
    static bool Renew(Launcher l) { l.Ukr.Look().GetAwaiter().GetResult(); return l.Ukr.Update((s, k) => { }).GetAwaiter().GetResult(); }
    static bool Neat() { return !Directory.Exists(P("game", "mods_off", ".ukrainian")) && !Directory.Exists(P("user", ".ukrainian-launcher")); }
    static void Translation()
    {
        const string A = "{\"A\":\"Їжак\"}", B = "{\"A\":\"Їжак і ґава\"}"; string rus = P("user", "localization_override", "rus"), mod = P("game", "mods", "UkrainianLanguage"), cards = Path.Combine(rus, "cards.json");
        Texts("1.0.0", A, true, false); var l = Begin("deu");
        Is(l.Ukr.Way == "" && l.Ukr.Stands(""), "ua: off at first"); Is(Pick(l, "mod"), "ua: mod " + last); Is(l.Ukr.Way == "mod" && l.Ukr.Stands("mod") && File.ReadAllText(Path.Combine(mod, "texts.ua")).Contains("cards") && File.Exists(Path.Combine(mod, "UkrainianLanguage.json")) && Directory.GetFiles(mod, "*.json").Length == 1 && !Directory.Exists(rus) && !Directory.Exists(P("game", "mods", "UaFont")), "ua: mod files");
        Is(Lang() == Set0("ukr") && Directory.GetFiles(Path.Combine(l.Backups, "settings")).Any(f => File.ReadAllText(f) == Set0("deu")), "ua: language set, the former settings kept"); Is(Neat(), "ua: nothing left behind");
        l.Apply((s, k) => { }).GetAwaiter().GetResult(); Is(l.Ukr.Way == "mod", "ua: stays through a start"); l.Ukr.Starting(true); Put(P("user", "steam", "7", "settings.save"), Set0("eng")); l.Ukr.Starting(false); Is(Lang() == Set0("ukr"), "ua: back after the clean game");
        Put(P("user", "steam", "7", "settings.save"), Set0("eng")); l.Ukr.Starting(false); Is(Lang() == Set0("eng"), "ua: English picked by the player stays");
        Is(Pick(l, "replace"), "ua: replace " + last); Is(l.Ukr.Way == "replace" && !Directory.Exists(mod) && File.ReadAllText(cards) == A && File.Exists(P("game", "mods", "UaFont", "UaFont.dll")) && Lang() == Set0("rus") && Neat(), "ua: replace files, no mod");
        Is(Pick(l, "mod") && !Directory.Exists(rus) && !Directory.Exists(P("game", "mods", "UaFont")) && l.Ukr.Way == "mod", "ua: back to mod"); Is(Pick(l, "") && l.Ukr.Way == "" && !Directory.Exists(mod) && !Directory.Exists(rus) && Lang() == Set0("deu") && Neat(), "ua: off, the first language is back");

        l = Begin("rus"); Put(cards, "{\"A\":\"Ёж\"}"); Is(l.Ukr.Way == "", "ua: Russian texts of the player are no translation"); Is(Pick(l, "replace") && File.ReadAllText(cards) == A, "ua: over own Russian texts"); Is(Pick(l, "mod") && File.ReadAllText(cards).Contains("Ёж"), "ua: own Russian texts are back with the mod");
        Is(Pick(l, "replace") && Pick(l, "") && File.ReadAllText(cards).Contains("Ёж") && Lang() == Set0("rus"), "ua: own Russian texts are back when off");
        l = Begin("rus"); Put(cards, B); Put(Path.Combine(rus, "own.json"), "{}"); Is(l.Ukr.Way == "replace" && !l.Ukr.Stands("replace") && !Renew(l) && File.ReadAllText(cards) == B, "ua: a hand-made replacement is seen and not renewed");
        Is(Pick(l, "mod") && !Directory.Exists(rus) && Directory.GetDirectories(U, "rus-ukrainian-*").Any(d => File.ReadAllText(Path.Combine(d, "cards.json")) == B && File.Exists(Path.Combine(d, "own.json"))), "ua: it is kept as a copy"); Is(Pick(l, "") && Lang() == Set0("eng"), "ua: off after a hand-made one");

        foreach (var way in new[] { "mod", "replace" })
        {
            Texts("1.0.0", A, true, false); l = Begin("eng"); Is(Pick(l, way), "ua: " + way); Put(P("user", "steam", "7", "settings.save"), Set0("fra")); Texts("1.1.0", B, true, false);
            Is(Renew(l) && l.Ukr.Mark.version == "1.1.0" && Lang() == Set0("fra") && l.Ukr.Way == way && !Renew(l), "ua: renewed once, language untouched, " + way);
            Put(P("game", "release_info.json"), "{\"version\":\"v0.116.0\"}"); Is(l.Ukr.State().Contains("0.115.0") && l.Ukr.State().Contains("0.116.0"), "ua: tells about another game version");
            var other = way == "mod" ? "replace" : "mod"; var was = Tree(P("game")) + Tree(P("user", "localization_override")) + Lang();
            Texts("1.2.0", "{\"A\":", true, false); Is(!Renewed(l) && Tree(P("game")) + Tree(P("user", "localization_override")) + Lang() == was, "ua: broken texts change nothing"); Texts("1.3.0", A, true, true); Is(!Renewed(l) && !Pick(l, other) && Tree(P("game")) + Tree(P("user", "localization_override")) + Lang() == was, "ua: broken download changes nothing");
            Texts("1.4.0", A, true, false); l.Ukr.Look().GetAwaiter().GetResult(); var held = way == "mod" ? Path.Combine(mod, "texts.ua") : P("game", "mods", "UaFont", "UaFont.dll");
            using (File.Open(held, FileMode.Open, FileAccess.Read, FileShare.None)) Is(!Pick(l, other), "ua: a held file stops it"); Is(Tree(P("game")) + Tree(P("user", "localization_override")) + Lang() == was && !l.Ukr.Broken && Neat(), "ua: and all is as before, " + way);
            // cut short: the old one is gone, the new one is not there yet
            Directory.CreateDirectory(P("game", "mods_off", ".ukrainian", "x")); if (way == "mod") Directory.Delete(mod, true); else Directory.Delete(rus, true); Put(P("user", "launcher-ukrainian.json"), "{\"before\":\"eng\",\"kept\":\"\",\"todo\":\"" + other + "\"}");
            Is(l.Ukr.Broken && !Renew(l) && l.Ukr.State().Contains("не завершилося"), "ua: a cut is noticed"); Is(Pick(l, other) && l.Ukr.Way == other && !l.Ukr.Broken && Neat(), "ua: and repaired"); Is(Pick(l, "") && l.Ukr.Way == "" && Lang() == Set0("eng"), "ua: off after the repair");
            Directory.Delete(P("repo", "translation"), true); File.Delete(P("repo", "translation.json")); var again = new Launcher(); again.Set.Game = l.Set.Game; again.Set.Saves = l.Set.Saves; again.Set.LauncherFrom = l.Set.LauncherFrom; Is(Pick(again, way) && again.Ukr.Way == way, "ua: works from the last download without a network");
        }
        l = Begin("eng"); Is(!Pick(l, "mod") && last.Message.Contains("немає в репозиторії") && l.Ukr.Way == "", "ua: none published"); 
        Texts("1.0.0", A, false, false); l = Begin(null); Is(Pick(l, "mod") && Lang() == Set0("ukr") && Pick(l, "") && Lang() == Set0("eng"), "ua: a game without a chosen language"); Is(Json.Map("{\"a\":\"" + "x\"}").Count == 1, "json");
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
