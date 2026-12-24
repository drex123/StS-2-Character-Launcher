using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace Sts2Launcher
{
    /// <summary>A problem worth showing to the person as it is, without technical details.</summary>
    public class Oops : Exception { public Oops(string text) : base(text) { } }

    // Lower-case names: they are the keys in catalog.json.
    public class Hero
    {
        public string id = "", name = "", version = "", author = "", description = "", image = "", character_id = "", min_game_version = "", sha256 = "";
        public long size;
        public List<string> parts = new List<string>();
    }
    public class Catalog { public int format = 1; public List<Hero> characters = new List<Hero>(); }

    public class Settings
    {
        public string Repo = Defaults.Repo, Game = "", Saves = "", Driver = "", PublishRepo = "";
        public Dictionary<string, bool> Mods = new Dictionary<string, bool>();
        public List<string> Options = new List<string>();
        public bool Update = true, Backup = true, CloseAfter = false, OldUnlockMoved = false;
    }

    public class InstalledMod { public string Id, Name, Version, Dir; public bool On; }

    public static class Json
    {
        static JavaScriptSerializer S() => new JavaScriptSerializer { MaxJsonLength = 50000000 };
        public static T Read<T>(string text) => S().Deserialize<T>(text.TrimStart('\uFEFF'));
        public static Dictionary<string, object> Map(string text) => S().Deserialize<Dictionary<string, object>>(text.TrimStart('\uFEFF'));
        public static string Write(object o)
        {
            // JavaScriptSerializer writes one line and escapes some signs; indent it so that git shows readable changes.
            var raw = S().Serialize(o); var b = new StringBuilder(); int depth = 0; bool str = false;
            for (int i = 0; i < raw.Length; i++)
            {
                char c = raw[i];
                if (str)
                {
                    if (c == '\\' && raw[i + 1] == 'u')
                    {
                        char real = (char)Convert.ToInt32(raw.Substring(i + 2, 4), 16);
                        if (real >= ' ' && real != '"' && real != '\\') { b.Append(real); i += 5; continue; }
                    }
                    b.Append(c);
                    if (c == '\\') b.Append(raw[++i]); else if (c == '"') str = false;
                    continue;
                }
                if (c == '"') { str = true; b.Append(c); }
                else if (c == '{' || c == '[') { b.Append(c); if (raw[i + 1] == '}' || raw[i + 1] == ']') b.Append(raw[++i]); else NewLine(b, ++depth); }
                else if (c == '}' || c == ']') { NewLine(b, --depth); b.Append(c); }
                else if (c == ',') { b.Append(c); NewLine(b, depth); }
                else if (c == ':') b.Append(": ");
                else b.Append(c);
            }
            return b.Append('\n').ToString();
        }
        static void NewLine(StringBuilder b, int depth) { b.Append('\n').Append(' ', depth * 2); }
    }

    public static class Files
    {
        public static readonly string Exe = AppDomain.CurrentDomain.BaseDirectory;
        public static string Data = Path.Combine(Exe, "LauncherData");
        public static void Log(string s)
        {
            try { Directory.CreateDirectory(Data); File.AppendAllText(Path.Combine(Data, "launcher.log"), DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + s + "\r\n"); } catch { }
        }
        public static string Hash(string file) { using (var f = File.OpenRead(file)) using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(f)).Replace("-", "").ToLowerInvariant(); }
        public static bool GoodId(string id) => id != null && Regex.IsMatch(id, "^[A-Za-z0-9_-]{1,60}$");
        /// <summary>Relative path from the catalog: only plain names, never out of the folder.</summary>
        public static bool GoodPath(string p) => !string.IsNullOrEmpty(p) && p.Split('/').All(x => Regex.IsMatch(x, @"^[A-Za-z0-9_-][A-Za-z0-9_.-]*$"));
        public static int Compare(string a, string b)
        {
            Version x, y;
            if (Version.TryParse((a ?? "").TrimStart('v'), out x) && Version.TryParse((b ?? "").TrimStart('v'), out y)) return x.CompareTo(y);
            return string.CompareOrdinal(a, b);
        }
    }

    /// <summary>Where characters come from: GitHub "owner/name", any web address or a folder.</summary>
    public class Source
    {
        static readonly HttpClient Http = Client();
        readonly string _root; readonly bool _web;
        static HttpClient Client()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var c = new HttpClient { Timeout = TimeSpan.FromSeconds(30) }; c.DefaultRequestHeaders.UserAgent.ParseAdd("STS2-Launcher"); return c;
        }
        public Source(string repo)
        {
            repo = (repo ?? "").Trim().TrimEnd('/');
            if (repo == "") throw new Oops("Не вказано репозиторій із персонажами. Впиши його в налаштуваннях у вигляді «власник/назва».");
            if (Directory.Exists(repo) && Path.IsPathRooted(repo)) { _root = repo; return; }
            _web = true;
            var m = Regex.Match(repo, @"^(?:https?://github\.com/)?([\w.-]+)/([\w.-]+?)(?:\.git)?$");
            _root = m.Success ? $"https://raw.githubusercontent.com/{m.Groups[1].Value}/{m.Groups[2].Value}/HEAD" : repo;
            if (!_root.StartsWith("http")) throw new Oops("Адресу репозиторію не розпізнано: " + repo);
        }
        public async Task<string> Text(string path)
        {
            if (!_web) return File.ReadAllText(Path.Combine(_root, path));
            using (var r = await Http.GetAsync($"{_root}/{path}?t={DateTime.UtcNow.Ticks}"))
            {
                if (r.StatusCode == HttpStatusCode.NotFound) throw new Oops("Репозиторій не знайдено або він приватний. Лаунчер читає лише публічні репозиторії.");
                r.EnsureSuccessStatusCode(); return Encoding.UTF8.GetString(await r.Content.ReadAsByteArrayAsync());
            }
        }
        public async Task Fetch(string path, Stream to, Action<long> got)
        {
            using (var from = await Open(path))
            {
                var buf = new byte[1 << 17]; int n;
                while (true)
                {
                    var read = from.ReadAsync(buf, 0, buf.Length);
                    if (await Task.WhenAny(read, Task.Delay(30000)) != read) throw new Oops("Завантаження зупинилося: сервер 30 секунд не відповідає. Спробуй ще раз.");
                    if ((n = read.Result) == 0) break;
                    await to.WriteAsync(buf, 0, n); got?.Invoke(n);
                }
            }
        }
        async Task<Stream> Open(string path)
        {
            if (!_web) return File.OpenRead(Path.Combine(_root, path));
            var r = await Http.GetAsync($"{_root}/{path}", HttpCompletionOption.ResponseHeadersRead); r.EnsureSuccessStatusCode(); return await r.Content.ReadAsStreamAsync();
        }
    }

    public class Launcher
    {
        public const string AppId = "2868840", OptionsMod = "LauncherOptions", OldUnlock = "SeverynUnlockAllCharacters";
        public Settings Set = new Settings();
        public Catalog Cat = new Catalog();
        public bool Offline; public string Problem = "";
        string SetFile => Path.Combine(Files.Data, "settings.json");
        string Cache => Path.Combine(Files.Data, "cache");
        public string Mods => Path.Combine(Set.Game, "mods");
        public string Off => Path.Combine(Set.Game, "mods_off");
        public string Backups => Path.Combine(Files.Data, "backups");
        public string UserData => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SlayTheSpire2");
        public string Saves => Set.Saves != "" ? Set.Saves : Path.Combine(UserData, "steam");

        public Launcher()
        {
            try { Directory.CreateDirectory(Files.Data); File.WriteAllText(Path.Combine(Files.Data, "write.test"), ""); File.Delete(Path.Combine(Files.Data, "write.test")); }
            catch { Files.Data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "STS2-Launcher"); Directory.CreateDirectory(Files.Data); }
            try { if (File.Exists(SetFile)) Set = Json.Read<Settings>(File.ReadAllText(SetFile)) ?? new Settings(); }
            catch (Exception e) { Files.Log("settings: " + e.Message); }
            Set.Mods = Set.Mods ?? new Dictionary<string, bool>(); Set.Options = Set.Options ?? new List<string>();
            if (string.IsNullOrWhiteSpace(Set.Repo)) Set.Repo = Defaults.Repo;
            if (!IsGame(Set.Game)) Set.Game = FindGame() ?? "";
        }
        public void Save() { File.WriteAllText(SetFile, Json.Write(Set)); }

        // ---------- the game ----------
        public static bool IsGame(string dir) => !string.IsNullOrEmpty(dir) && File.Exists(Path.Combine(dir, "SlayTheSpire2.exe"));
        public static string SteamDir()
        {
            foreach (var key in new[] { @"HKEY_CURRENT_USER\Software\Valve\Steam|SteamPath", @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam|InstallPath" })
            {
                var k = key.Split('|'); var v = Registry.GetValue(k[0], k[1], null) as string;
                if (!string.IsNullOrEmpty(v) && File.Exists(Path.Combine(v, "steam.exe"))) return Path.GetFullPath(v);
            }
            return null;
        }
        static string FindGame()
        {
            var steam = SteamDir(); if (steam == null) return null;
            var roots = new List<string> { steam }; var vdf = Path.Combine(steam, @"steamapps\libraryfolders.vdf");
            if (File.Exists(vdf)) foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\"")) roots.Add(m.Groups[1].Value.Replace(@"\\", @"\"));
            return roots.Select(r => Path.Combine(r, @"steamapps\common\Slay the Spire 2")).FirstOrDefault(IsGame);
        }
        public string GameVersion()
        {
            try { return ((string)Json.Map(File.ReadAllText(Path.Combine(Set.Game, "release_info.json")))["version"]).TrimStart('v'); } catch { return ""; }
        }
        public static bool Running() => Process.GetProcessesByName("SlayTheSpire2").Length > 0;
        void Ready()
        {
            if (!IsGame(Set.Game)) throw new Oops("Гру не знайдено. Вкажи теку Slay the Spire 2 у налаштуваннях.");
            if (Running()) throw new Oops("Гра вже запущена. Закрий її та спробуй ще раз.");
        }

        // ---------- mods ----------
        public List<InstalledMod> Installed()
        {
            var list = new List<InstalledMod>();
            if (!IsGame(Set.Game)) return list;
            foreach (var on in new[] { true, false })
            {
                var root = on ? Mods : Off; if (!Directory.Exists(root)) continue;
                foreach (var dir in Directory.GetDirectories(root))
                {
                    if (Path.GetFileName(dir).StartsWith(".")) continue;
                    foreach (var file in Directory.GetFiles(dir, "*.json"))
                        try
                        {
                            var m = Json.Map(File.ReadAllText(file)); object id, name, ver;
                            if (!m.TryGetValue("id", out id) || !(id is string) || list.Any(x => x.Id == (string)id)) continue;
                            m.TryGetValue("name", out name); m.TryGetValue("version", out ver);
                            list.Add(new InstalledMod { Id = (string)id, Name = name as string ?? (string)id, Version = ver as string ?? "", Dir = dir, On = on }); break;
                        }
                        catch (Exception e) { Files.Log("manifest " + file + ": " + e.Message); }
                }
            }
            return list;
        }
        void Turn(InstalledMod m, bool on)
        {
            if (m.On == on) return;
            var to = Path.Combine(on ? Mods : Off, Path.GetFileName(m.Dir));
            Directory.CreateDirectory(on ? Mods : Off);
            if (Directory.Exists(to)) throw new Oops("Тека вже існує, тому мод не перенесено: " + to);
            Directory.Move(m.Dir, to); m.Dir = to; m.On = on; Files.Log((on ? "on " : "off ") + m.Id);
        }

        // ---------- catalog ----------
        public async Task Load()
        {
            Offline = false; Problem = ""; var file = Path.Combine(Cache, "catalog.json"); Directory.CreateDirectory(Cache);
            try
            {
                var src = new Source(Set.Repo); var text = await src.Text("catalog.json"); Cat = Check(Json.Read<Catalog>(text)); File.WriteAllText(file, text);
                foreach (var h in Cat.characters)
                    try
                    {
                        if (h.image == "" || File.Exists(ImageFile(h))) continue;
                        using (var m = new MemoryStream()) { await src.Fetch(h.image, m, null); File.WriteAllBytes(ImageFile(h), m.ToArray()); }
                    }
                    catch (Exception e) { Files.Log("image " + h.id + ": " + e.Message); }
            }
            catch (Exception e)
            {
                Files.Log("catalog: " + e); Offline = true; Problem = e is Oops ? e.Message : "Не вдалося зв'язатися з GitHub. Встановлені персонажі працюють і без мережі.";
                Cat = new Catalog();
                try { if (File.Exists(file)) Cat = Check(Json.Read<Catalog>(File.ReadAllText(file))); } catch { }
            }
        }
        static Catalog Check(Catalog c)
        {
            if (c == null || c.characters == null) throw new Oops("Список персонажів у репозиторії пошкоджено.");
            if (c.format > 1) throw new Oops("Репозиторій потребує новішої версії лаунчера.");
            c.characters = c.characters.Where(h => h != null && Files.GoodId(h.id) && h.parts != null && h.parts.Count > 0 && h.parts.All(Files.GoodPath) && (string.IsNullOrEmpty(h.image) || Files.GoodPath(h.image))).ToList();
            foreach (var h in c.characters) h.image = h.image ?? "";
            return c;
        }
        public string ImageFile(Hero h) => Path.Combine(Cache, h.id + "-" + h.version.Replace('.', '_') + Path.GetExtension(h.image));

        public async Task Install(Hero h, Action<string, double> say)
        {
            Ready();
            var temp = Path.Combine(Off, ".download"); if (Directory.Exists(temp)) Directory.Delete(temp, true); Directory.CreateDirectory(temp);
            try
            {
                var zip = Path.Combine(temp, "mod.zip"); var src = new Source(Set.Repo); long done = 0;
                using (var f = File.Create(zip))
                    foreach (var p in h.parts) await src.Fetch(p, f, n => { done += n; say($"Завантажую: {h.name}, {done / 1048576} з {Math.Max(1, h.size / 1048576)} МБ", h.size > 0 ? Math.Min(1, (double)done / h.size) : 0); });
                if (!string.Equals(await Task.Run(() => Files.Hash(zip)), h.sha256, StringComparison.OrdinalIgnoreCase)) throw new Oops($"Файл персонажа «{h.name}» завантажився з помилкою. Нічого не змінено, спробуй ще раз.");
                var fresh = Path.Combine(temp, h.id);
                await Task.Run(() => Unzip(zip, fresh));
                if (!File.Exists(Path.Combine(fresh, h.id + ".json"))) throw new Oops($"В архіві персонажа «{h.name}» немає файла {h.id}.json.");
                Ready();
                var old = Installed().FirstOrDefault(m => m.Id == h.id); string keep = null;
                if (old != null)
                {   // the previous version stays in mods_off/.previous
                    keep = Path.Combine(Off, ".previous", h.id); Directory.CreateDirectory(Path.GetDirectoryName(keep));
                    if (Directory.Exists(keep)) Directory.Delete(keep, true); Directory.Move(old.Dir, keep);
                }
                try { Directory.CreateDirectory(Mods); Directory.Move(fresh, Path.Combine(Mods, h.id)); }
                catch { if (keep != null) Directory.Move(keep, old.Dir); throw; }
                Files.Log($"installed {h.id} {h.version}" + (old != null ? " over " + old.Version : ""));
            }
            finally { try { Directory.Delete(temp, true); } catch (Exception e) { Files.Log("temp: " + e.Message); } }
        }
        static void Unzip(string zip, string to)
        {
            var root = Path.GetFullPath(to) + "\\"; Directory.CreateDirectory(root); long total = 0;
            using (var z = ZipFile.OpenRead(zip))
                foreach (var e in z.Entries)
                {
                    if (e.FullName.EndsWith("/")) continue;
                    var path = Path.GetFullPath(Path.Combine(root, e.FullName));
                    if (!path.StartsWith(root, StringComparison.OrdinalIgnoreCase) || (total += e.Length) > 2000000000L) throw new Oops("Архів персонажа має неприпустимий вміст. Його не встановлено.");
                    Directory.CreateDirectory(Path.GetDirectoryName(path)); e.ExtractToFile(path);
                }
        }
        /// <summary>Removes the files of a character that can be downloaded again.</summary>
        public void Remove(Hero h)
        {
            Ready(); foreach (var m in Installed().Where(m => m.Id == h.id)) { Directory.Delete(m.Dir, true); Files.Log("removed " + m.Id); }
        }

        // ---------- start ----------
        public bool Wanted(string id, bool now) { bool on; return Set.Mods.TryGetValue(id, out on) ? on : now; }
        public bool HasUpdate(Hero h, InstalledMod m) => m != null && Files.Compare(h.version, m.Version) > 0;

        /// <summary>Characters about to be switched off that still have a run in progress.</summary>
        public List<string> RunsAtRisk()
        {
            var off = Installed().Where(m => !Wanted(m.Id, m.On)).ToList(); var hit = new List<string>();
            try
            {
                if (Directory.Exists(Saves))
                    foreach (var f in Directory.GetFiles(Saves, "current_run*.save", SearchOption.AllDirectories).Where(f => f.Contains("\\modded\\")))
                    {
                        var text = File.ReadAllText(f);
                        foreach (var m in off)
                        {
                            var h = Cat.characters.FirstOrDefault(x => x.id == m.Id); var key = "CHARACTER." + (string.IsNullOrEmpty(h?.character_id) ? m.Id.ToUpperInvariant() : h.character_id);
                            if (text.Contains("\"" + key + "\"") && !hit.Contains(m.Name)) hit.Add(m.Name);
                        }
                    }
            }
            catch (Exception e) { Files.Log("runs: " + e.Message); }
            return hit;
        }
        public async Task Apply(Action<string, double> say)
        {
            Ready(); Save();
            foreach (var h in Cat.characters)
            {
                var m = Installed().FirstOrDefault(x => x.Id == h.id);
                if (!Wanted(h.id, m != null && m.On)) continue;
                if (m == null || (Set.Update && HasUpdate(h, m)))
                    try { await Install(h, say); }
                    catch (Exception e) when (m != null) { Files.Log("update " + h.id + ": " + e); } // the installed version still works
            }
            say("Готую моди", 1);
            foreach (var m in Installed().Where(m => m.Id != OptionsMod)) Turn(m, Wanted(m.Id, m.On));
            WriteOptions();
        }
        void WriteOptions()
        {
            var have = Installed().FirstOrDefault(m => m.Id == OptionsMod);
            if (Set.Options.Count == 0) { if (have != null) Turn(have, false); return; }
            if (have != null) Turn(have, true);
            var dir = Path.Combine(Mods, OptionsMod); Directory.CreateDirectory(dir);
            foreach (var n in new[] { "LauncherOptions.dll", "LauncherOptions.json" })
                using (var from = typeof(Launcher).Assembly.GetManifestResourceStream(n)) using (var to = File.Create(Path.Combine(dir, n))) from.CopyTo(to);
            File.WriteAllLines(Path.Combine(dir, "options.txt"), Set.Options);
        }
        /// <summary>The older one-purpose mod would override the tick for characters: replace it with that tick, once.</summary>
        public void MoveOldUnlock()
        {
            if (Set.OldUnlockMoved || !IsGame(Set.Game) || Running()) return;
            var m = Installed().FirstOrDefault(x => x.Id == OldUnlock);
            if (m != null && m.On) { if (!Set.Options.Contains("characters")) Set.Options.Add("characters"); Set.Mods[OldUnlock] = false; }
            Set.OldUnlockMoved = true; Save();
        }
        public string Arguments(bool clean) => ((clean ? "--nomods " : "") + (Set.Driver != "" ? "--rendering-driver " + Set.Driver : "")).Trim();
        public void Start(bool clean)
        {
            Ready(); var args = Arguments(clean); var steam = SteamDir(); Files.Log("start " + (clean ? "clean " : "modded ") + args);
            if (steam != null) { Process.Start(new ProcessStartInfo(Path.Combine(steam, "steam.exe"), ("-applaunch " + AppId + " " + args).Trim()) { UseShellExecute = false }); return; }
            var p = new ProcessStartInfo(Path.Combine(Set.Game, "SlayTheSpire2.exe"), args) { UseShellExecute = false, WorkingDirectory = Set.Game };
            p.EnvironmentVariables["SteamAppId"] = AppId; Process.Start(p);
        }

        // ---------- saves ----------
        public string Backup(string note = "")
        {
            if (!Directory.Exists(Saves)) return null;
            Directory.CreateDirectory(Backups); var file = Path.Combine(Backups, DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss-fff") + note + ".zip");
            ZipFile.CreateFromDirectory(Saves, file, CompressionLevel.Fastest, false, Encoding.UTF8);
            foreach (var old in Directory.GetFiles(Backups, "????-??-??_??-??-??*.zip").OrderByDescending(f => f).Skip(15)) File.Delete(old);
            return file;
        }
        public void Restore(string zip)
        {
            Ready(); Backup("-перед-відновленням"); var root = Path.GetFullPath(Saves) + "\\";
            using (var z = ZipFile.OpenRead(zip))
                foreach (var e in z.Entries.Where(e => !e.FullName.EndsWith("/") && !e.FullName.EndsWith("\\")))
                {
                    var path = Path.GetFullPath(Path.Combine(root, e.FullName)); if (!path.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new Oops("Це не копія збережень.");
                    Directory.CreateDirectory(Path.GetDirectoryName(path)); e.ExtractToFile(path, true);
                }
            Files.Log("restored " + zip);
        }
    }
}
