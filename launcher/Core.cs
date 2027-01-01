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
        /// <summary>Mod ids this character had before it was renamed.</summary>
        public List<string> replaces = new List<string>();
        /// <summary>Game versions it has a library for, see Builds. Empty: one library for min_game_version and newer. An older launcher looks at min_game_version alone.</summary>
        public List<string> builds = new List<string>();
        /// <summary>The repository it was read from.</summary>
        [ScriptIgnore] public string From = "";
        /// <summary>Cards, items and animations for the character's page. Null when the author has not published them.</summary>
        public GalleryRef gallery;
    }
    public class Catalog { public int format = 1; public List<Hero> characters = new List<Hero>(); }

    /// <summary>One author's repository and what was read from it.</summary>
    public class Shelf { public string Repo = "", Author = "", Link = "", Problem = ""; public List<Hero> Heroes = new List<Hero>(); }

    public class Settings
    {
        public string Repo = "" /* version 1.0 had a single one */, Game = "", Saves = "", Driver = "", PublishRepo = "", PublishTo = "", LauncherFrom = "" /* empty: the launcher's own repository */;
        public Dictionary<string, bool> Mods = new Dictionary<string, bool>();
        public List<string> Options = new List<string>(), Repos = new List<string>();
        /// <summary>Mod id: the repository it was installed from. Only that author may update it.</summary>
        public Dictionary<string, string> From = new Dictionary<string, string>();
        public bool Update = true, UpdateSelf = true, Backup = true, CloseAfter = false, OldUnlockMoved = false;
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
        public readonly string Author, Link = "";
        static HttpClient Client()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var c = new HttpClient { Timeout = TimeSpan.FromSeconds(30) }; c.DefaultRequestHeaders.UserAgent.ParseAdd("STS2-Launcher"); return c;
        }
        public Source(string repo)
        {
            repo = (repo ?? "").Trim().TrimEnd('/');
            if (repo == "") throw new Oops("Не вказано репозиторій із персонажами. Впиши його в налаштуваннях у вигляді «власник/назва».");
            if (Directory.Exists(repo) && Path.IsPathRooted(repo)) { _root = repo; Author = Path.GetFileName(repo); return; }
            _web = true;
            var m = Regex.Match(repo, @"^(?:https?://github\.com/)?([\w.-]+)/([\w.-]+?)(?:\.git)?$");
            Author = m.Success ? m.Groups[1].Value : repo; if (m.Success) Link = $"https://github.com/{m.Groups[1].Value}/{m.Groups[2].Value}";
            _root = m.Success ? $"https://raw.githubusercontent.com/{m.Groups[1].Value}/{m.Groups[2].Value}/HEAD" : repo;
            if (!_root.StartsWith("http")) throw new Oops("Адресу репозиторію не розпізнано: " + repo);
        }
        public async Task<string> Text(string path)
        {
            if (!_web) return File.ReadAllText(Path.Combine(_root, path));
            using (var r = await Http.GetAsync($"{_root}/{path}?t={DateTime.UtcNow.Ticks}"))
            {
                if (r.StatusCode == HttpStatusCode.NotFound) throw new Oops("Персонажів поки немає: репозиторій порожній або закритий.");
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
        public List<Shelf> Shelves = new List<Shelf>();
        public readonly Ukrainian Ukr;
        /// <summary>Every character once. When two authors use the same mod id, the installed one counts, else the first in the list.</summary>
        public List<Hero> Heroes => Shelves.SelectMany(s => s.Heroes).Where(Mine).ToList();
        public bool Mine(Hero h) => Rival(h) == null;
        public Shelf Rival(Hero h)
        {
            var all = Shelves.Where(s => s.Heroes.Any(x => Same(x.id, h.id))).ToList(); string from; Set.From.TryGetValue(h.id, out from);
            var owner = all.FirstOrDefault(s => Same(s.Repo, from));
            if (owner == null && from != null && Set.Repos.Any(r => Same(r, from))) owner = new Shelf { Repo = from, Author = from }; // its author's list is not readable right now
            owner = owner ?? all.First(); return Same(owner.Repo, h.From) ? null : owner;
        }
        static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        string SetFile => Path.Combine(Files.Data, "settings.json");
        string Cache => Path.Combine(Files.Data, "cache");
        public string Mods => Path.Combine(Set.Game, "mods");
        public string Off => Path.Combine(Set.Game, "mods_off");
        public string Backups => Path.Combine(Files.Data, "backups");
        /// <summary>The game's data folder: the one that holds the saves when their place is set by hand.</summary>
        public string UserData => Set.Saves != "" ? Path.GetDirectoryName(Set.Saves.TrimEnd('\\', '/')) : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SlayTheSpire2");
        public string Saves => Set.Saves != "" ? Set.Saves : Path.Combine(UserData, "steam");

        public Launcher()
        {
            Ukr = new Ukrainian(this);
            try { Directory.CreateDirectory(Files.Data); File.WriteAllText(Path.Combine(Files.Data, "write.test"), ""); File.Delete(Path.Combine(Files.Data, "write.test")); }
            catch { Files.Data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "STS2-Launcher"); Directory.CreateDirectory(Files.Data); }
            try { if (File.Exists(SetFile)) Set = Json.Read<Settings>(File.ReadAllText(SetFile)) ?? new Settings(); }
            catch (Exception e) { Files.Log("settings: " + e.Message); }
            Set.Mods = Set.Mods ?? new Dictionary<string, bool>(); Set.Options = Set.Options ?? new List<string>();
            Set.From = Set.From ?? new Dictionary<string, string>(); Set.Repos = Set.Repos ?? new List<string>();
            if (Set.Repos.Count == 0) { Set.Repos.AddRange(Defaults.Repos); if (!string.IsNullOrWhiteSpace(Set.Repo) && !Set.Repos.Any(r => Same(r, Set.Repo))) Set.Repos.Add(Set.Repo); }
            Set.Repo = "";
            if (!IsGame(Set.Game)) Set.Game = FindGame() ?? "";
        }
        public string Home => string.IsNullOrEmpty(Set.LauncherFrom) ? Defaults.Repos[0] : Set.LauncherFrom;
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
        /// <summary>For the eye only: the chosen Steam branch. What to install is decided by the version itself.</summary>
        public string Branch()
        {
            try
            {
                var file = Path.GetFullPath(Path.Combine(Set.Game, @"..\..\appmanifest_" + AppId + ".acf")); if (!File.Exists(file)) return "";
                var key = Regex.Match(File.ReadAllText(file), "\"BetaKey\"\\s+\"([^\"]*)\"").Groups[1].Value; return key == "" || key == "public" ? " (звичайна)" : " (бета)";
            }
            catch { return ""; }
        }
        public static bool Running() => Process.GetProcessesByName("SlayTheSpire2").Length > 0;
        public void Ready()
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
        public void Turn(InstalledMod m, bool on)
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
            Directory.CreateDirectory(Cache);
            Shelves = (await Task.WhenAll(Set.Repos.Where(r => !string.IsNullOrWhiteSpace(r)).Distinct(StringComparer.OrdinalIgnoreCase).Select(Read))).ToList();
            foreach (var m in Installed()) { var h = Heroes.FirstOrDefault(x => x.id == m.Id); if (h != null && !Set.From.ContainsKey(m.Id)) Set.From[m.Id] = h.From; }
            Save();
        }
        /// <summary>The installed mod that this character replaces under its new id. Another author's mod is never taken.</summary>
        public InstalledMod Former(Hero h)
        {
            if (h.replaces.Count == 0 || !Mine(h)) return null;
            return Installed().FirstOrDefault(m => { string from; return h.replaces.Contains(m.Id) && !Heroes.Any(x => Same(x.id, m.Id)) && (!Set.From.TryGetValue(m.Id, out from) || Same(from, h.From)); });
        }
        void Retire(Hero h, InstalledMod old)
        {
            var keep = Path.Combine(Off, ".previous", old.Id); Directory.CreateDirectory(Path.GetDirectoryName(keep));
            if (Directory.Exists(keep)) Directory.Delete(keep, true); Directory.Move(old.Dir, keep);
            Set.Mods.Remove(old.Id); Set.From.Remove(old.Id); Save(); Files.Log($"{old.Id} replaced by {h.id}");
        }
        /// <summary>The tick for a character; a renamed one takes over the tick of its former id.</summary>
        public bool Ticked(Hero h, InstalledMod m)
        {
            var old = m == null && !Set.Mods.ContainsKey(h.id) ? Former(h) : null;
            return old != null ? Wanted(old.Id, old.On) : Wanted(h.id, m != null && m.On);
        }
        async Task<Shelf> Read(string repo)
        {
            var shelf = new Shelf { Repo = repo, Author = repo }; var file = Path.Combine(Cache, Plain(repo) + "-catalog.json");
            try
            {
                var src = new Source(repo); shelf.Author = src.Author; shelf.Link = src.Link;
                var text = await src.Text("catalog.json"); shelf.Heroes = Check(Json.Read<Catalog>(text), repo).characters; File.WriteAllText(file, text);
                foreach (var h in shelf.Heroes)
                    try
                    {
                        if (h.image == "" || File.Exists(ImageFile(h))) continue;
                        using (var m = new MemoryStream()) { await src.Fetch(h.image, m, null); File.WriteAllBytes(ImageFile(h), m.ToArray()); }
                    }
                    catch (Exception e) { Files.Log("image " + h.id + ": " + e.Message); }
                if (shelf.Heroes.Count == 0) shelf.Problem = "Персонажів поки немає.";
            }
            catch (Oops e) { shelf.Problem = e.Message; Files.Log("catalog " + repo + ": " + e.Message); }
            catch (Exception e)
            {
                Files.Log("catalog " + repo + ": " + e); shelf.Problem = "Не вдалося зв'язатися з GitHub. Встановлені персонажі працюють і без мережі.";
                try { if (File.Exists(file)) shelf.Heroes = Check(Json.Read<Catalog>(File.ReadAllText(file)), repo).characters; } catch { }
            }
            return shelf;
        }
        static string Plain(string s) => Regex.Replace(s ?? "", "[^A-Za-z0-9-]", "_");
        static Catalog Check(Catalog c, string repo)
        {
            if (c == null || c.characters == null) throw new Oops("Список персонажів у репозиторії пошкоджено.");
            if (c.format > 1) throw new Oops("Репозиторій потребує новішої версії лаунчера.");
            c.characters = c.characters.Where(h => h != null && Files.GoodId(h.id) && h.parts != null && h.parts.Count > 0 && h.parts.All(Files.GoodPath) && (string.IsNullOrEmpty(h.image) || Files.GoodPath(h.image))).ToList();
            // the launcher's own mods cannot come from outside
            c.characters = c.characters.Where(h => !Same(h.id, OptionsMod) && !Same(h.id, OldUnlock) && !Ukrainian.Own(h.id)).GroupBy(h => h.id.ToLowerInvariant()).Select(g => g.First()).ToList();
            foreach (var h in c.characters) { h.image = h.image ?? ""; h.name = string.IsNullOrWhiteSpace(h.name) ? h.id : h.name; h.version = h.version ?? ""; h.description = h.description ?? ""; h.replaces = h.replaces ?? new List<string>(); h.builds = (h.builds ?? new List<string>()).Where(Builds.Good).ToList(); h.From = repo; var g = h.gallery; if (g != null && (!Files.GoodPath(g.data) || g.data_sha256 == null || !Regex.IsMatch(g.data_sha256, "^[0-9a-fA-F]{64}$") || !string.IsNullOrEmpty(g.motion) && !Files.GoodPath(g.motion))) h.gallery = null; else if (g != null) g.motion = g.motion ?? ""; }
            return c;
        }
        public string ImageFile(Hero h) => Path.Combine(Cache, Plain(h.From) + "-" + h.id + "-" + Plain(h.version) + Path.GetExtension(h.image));

        public async Task Install(Hero h, Action<string, double> say)
        {
            Ready();
            var temp = Path.Combine(Off, ".download"); if (Directory.Exists(temp)) Directory.Delete(temp, true); Directory.CreateDirectory(temp);
            try
            {
                var zip = Path.Combine(temp, "mod.zip"); var src = new Source(h.From); long done = 0;
                using (var f = File.Create(zip))
                    foreach (var p in h.parts) await src.Fetch(p, f, n => { done += n; say($"Завантажую: {h.name}, {done / 1048576} з {Math.Max(1, h.size / 1048576)} МБ", h.size > 0 ? Math.Min(1, (double)done / h.size) : 0); });
                if (!string.Equals(await Task.Run(() => Files.Hash(zip)), h.sha256, StringComparison.OrdinalIgnoreCase)) throw new Oops($"Файл персонажа «{h.name}» завантажився з помилкою. Нічого не змінено, спробуй ще раз.");
                var fresh = Path.Combine(temp, h.id);
                await Task.Run(() => Unzip(zip, fresh));
                if (!File.Exists(Path.Combine(fresh, h.id + ".json"))) throw new Oops($"В архіві персонажа «{h.name}» немає файла {h.id}.json.");
                Builds.Use(fresh, h.id, GameVersion()); Ready();
                var old = Installed().FirstOrDefault(m => m.Id == h.id); string keep = null;
                if (old != null && CarryLook(old.Dir, fresh)) Files.Log("kept the player's interface of " + h.id); // before anything is moved: an error leaves the old version whole
                if (old != null)
                {   // the previous version stays in mods_off/.previous
                    keep = Path.Combine(Off, ".previous", h.id); Directory.CreateDirectory(Path.GetDirectoryName(keep));
                    if (Directory.Exists(keep)) Directory.Delete(keep, true); Directory.Move(old.Dir, keep);
                }
                try { Directory.CreateDirectory(Mods); Directory.Move(fresh, Path.Combine(Mods, h.id)); }
                catch { if (keep != null) Directory.Move(keep, old.Dir); throw; }
                Set.From[h.id] = h.From; Save();
                Files.Log($"installed {h.id} {h.version} from {h.From}" + (old != null ? " over " + old.Version : ""));
            }
            finally { try { Directory.Delete(temp, true); } catch (Exception e) { Files.Log("temp: " + e.Message); } }
        }
        /// <summary>The player's own look of the counters. The Hero Studio puts it beside the mod: interface.hud and interface\*.png.</summary>
        public static List<string> LookFiles(string dir)
        {
            var hud = Path.Combine(dir, "interface.hud"); var pics = Path.Combine(dir, "interface"); var list = new List<string>();
            if (!File.Exists(hud)) return list;
            list.Add("interface.hud");
            if (Directory.Exists(pics)) list.AddRange(Directory.GetFiles(pics, "*.png").Select(Path.GetFileName).Where(n => Regex.IsMatch(n, @"^[a-z0-9]+\.png$")).Select(n => Path.Combine("interface", n)));
            return list;
        }
        /// <summary>Copies that look into another folder of the same mod. A look that came with the mod itself wins.</summary>
        public static bool CarryLook(string from, string to)
        {
            var files = LookFiles(from); if (files.Count == 0 || File.Exists(Path.Combine(to, "interface.hud"))) return false;
            foreach (var n in files) { var t = Path.Combine(to, n); Directory.CreateDirectory(Path.GetDirectoryName(t)); File.Copy(Path.Combine(from, n), t, true); }
            return true;
        }
        public static void Unzip(string zip, string to)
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
        /// <summary>Removes the files of a character that can be downloaded again. The player's own look cannot: a copy goes to mods_off\.previous\(id)-interface.</summary>
        public void Remove(Hero h)
        {
            Ready(); foreach (var m in Installed().Where(m => m.Id == h.id))
            {
                var spare = Path.Combine(Off, ".previous", m.Id + "-interface");
                if (LookFiles(m.Dir).Count > 0) { if (Directory.Exists(spare)) Directory.Delete(spare, true); CarryLook(m.Dir, spare); }
                Directory.Delete(m.Dir, true); Files.Log("removed " + m.Id);
            }
            Set.From.Remove(h.id);
        }

        // ---------- start ----------
        public bool Wanted(string id, bool now) { bool on; return Set.Mods.TryGetValue(id, out on) ? on : now; }
        public bool HasUpdate(Hero h, InstalledMod m) => m != null && Files.Compare(h.version, m.Version) > 0;

        /// <summary>The character does not ask for a newer game than the installed one.</summary>
        public bool Fits(Hero h) { var game = GameVersion(); return h.builds.Count > 0 ? Builds.Pick(h.builds, game) != null : game == "" || string.IsNullOrEmpty(h.min_game_version) || Files.Compare(game, h.min_game_version) >= 0; }
        /// <summary>The game version it asks for, in words.</summary>
        public static string Needs(Hero h) => h.builds.Count > 0 ? Builds.Words(h.builds) : h.min_game_version + " або новіша";
        /// <summary>Installed, ticked characters with a newer version that suits this game.</summary>
        public List<Hero> Pending()
        {
            var here = Installed(); return Heroes.Where(h => { var m = here.FirstOrDefault(x => x.Id == h.id); return HasUpdate(h, m) && Ticked(h, m) && Fits(h); }).ToList();
        }
        /// <summary>Installs what is pending. One failure does not stop the others: the installed version stays in place.</summary>
        public async Task<string> UpdateAll(Action<string, double> say)
        {
            var done = new List<string>(); var failed = new List<string>();
            foreach (var h in Pending())
                try { await Install(h, say); done.Add(h.name + " " + h.version); }
                catch (Exception e) { Files.Log("auto-update " + h.id + ": " + e); failed.Add(h.name); }
            return string.Join(" ", new[] { done.Count > 0 ? "Оновлено: " + string.Join(", ", done) + "." : "", failed.Count > 0 ? "Не вдалося оновити: " + string.Join(", ", failed) + ". Стара версія працює далі." : "" }.Where(x => x != ""));
        }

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
                            var h = Heroes.FirstOrDefault(x => x.id == m.Id); var key = "CHARACTER." + (string.IsNullOrEmpty(h?.character_id) ? m.Id.ToUpperInvariant() : h.character_id);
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
            foreach (var h in Heroes)
            {
                var m = Installed().FirstOrDefault(x => x.Id == h.id);
                var old = Former(h); bool want = Ticked(h, m); if (old != null) Set.Mods[h.id] = want;
                if (!want) { if (old != null) Turn(old, false); continue; }
                if (m == null || (Set.Update && HasUpdate(h, m) && Fits(h)))
                    try { await Install(h, say); }
                    catch (Exception e) when (m != null || old != null) { Files.Log("update " + h.id + ": " + e); } // the installed version still works
                if (old == null) continue;
                if (Installed().Any(x => x.Id == h.id)) Retire(h, old); else Set.Mods[old.Id] = true;
            }
            say("Готую моди", 1);
            foreach (var m in Installed().Where(m => m.Id != OptionsMod && !Ukrainian.Own(m.Id))) Turn(m, Wanted(m.Id, m.On));
            Suit(); WriteOptions();
        }
        /// <summary>The game may have moved between the stable version and the beta since the last start: gives every mod that is on the library for the present one.</summary>
        void Suit()
        {
            var game = GameVersion();
            foreach (var m in Installed().Where(m => m.On))
                try { if (Builds.Use(m.Dir, m.Id, game)) Files.Log($"{m.Id}: library for the game {game}"); }
                catch (Exception e) { Files.Log("builds " + m.Id + ": " + e); throw new Oops($"Не вдалося підготувати «{m.Name}» до версії гри {game}. Закрий гру й спробуй ще раз."); }
        }
        /// <summary>A helper mod of the launcher. Besides the usual library it may carry others, named "(game versions)~(id).dll", see Builds.</summary>
        public void Helper(string id, string dir)
        {
            Embedded(id + ".json", dir); var name = Library(id);
            using (var from = typeof(Launcher).Assembly.GetManifestResourceStream(name)) using (var to = File.Create(Path.Combine(dir, id + ".dll"))) from.CopyTo(to);
            if (name.Contains("~")) Builds.Ask(Path.Combine(dir, id + ".json"), name.Split('~')[0]);
        }
        /// <summary>The resource with the library of a helper mod for the present game. Where none suits it is the newest: the manifest then keeps the game from loading it.</summary>
        public string Library(string id)
        {
            const string newest = "0.115.0"; // as in the manifests
            var others = typeof(Launcher).Assembly.GetManifestResourceNames().Where(n => n.EndsWith("~" + id + ".dll")).Select(n => n.Split('~')[0]).ToList();
            var range = Builds.Pick(others.Concat(new[] { newest }), GameVersion()); return range == null || range == newest ? id + ".dll" : range + "~" + id + ".dll";
        }
        public static void Embedded(string name, string dir) { using (var from = typeof(Launcher).Assembly.GetManifestResourceStream(name)) using (var to = File.Create(Path.Combine(dir, name))) from.CopyTo(to); }
        void WriteOptions()
        {
            var have = Installed().FirstOrDefault(m => m.Id == OptionsMod);
            if (Set.Options.Count == 0) { if (have != null) Turn(have, false); return; }
            if (have != null) Turn(have, true);
            var dir = Path.Combine(Mods, OptionsMod); Directory.CreateDirectory(dir);
            Helper(OptionsMod, dir);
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
            Ready(); try { Ukr.Starting(clean); } catch (Exception e) { Files.Log("language: " + e.Message); } var args = Arguments(clean); var steam = SteamDir(); Files.Log("start " + (clean ? "clean " : "modded ") + args);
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
