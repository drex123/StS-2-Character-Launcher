# Installing and updating a character on temporary folders: the player's own look of the counters must survive.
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
        }
        finally { Directory.Delete(T, true); }
        Console.WriteLine((bad == 0 ? "OK " : "FAILED " + bad + " of ") + n + " checks"); return bad;
    }
}
'@)
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /out:$dir\test.exe /r:$dir\STS2-Launcher.exe "/lib:$env:windir\Microsoft.NET\Framework64\v4.0.30319\WPF" /r:PresentationCore.dll /r:PresentationFramework.dll /r:WindowsBase.dll /r:System.Xaml.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll $dir\test.cs
$code = 1; if (Test-Path "$dir\test.exe") { & "$dir\test.exe"; $code = $LASTEXITCODE }
Remove-Item -Recurse -Force $dir; exit $code
