using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Sts2Launcher
{
    /// <summary>translation.json in the launcher's repository: the newest Ukrainian texts. The archive holds texts/*.json, one flat table per file, and may hold mods/(id)/, needed only by the replacement, and builds/(game versions)/texts/*.json, see Builds: the texts that are different in another version of the game.</summary>
    public class UaRelease { public int format = 1; public string version = "", game = "", file = "", sha256 = "", author = "", link = ""; public long size; }
    /// <summary>Lies beside the installed texts, in either way: what the launcher has put there. build: the folder in builds the texts were completed from, empty for the newest game; on: the game's version at that time.</summary>
    public class UaMark { public string version = "", game = "", build = "", on = ""; public List<string> mods = new List<string>(); }
    /// <summary>In the game's data folder, so that every copy of the launcher sees the same: the player's language before the translation, the last one that the launcher wrote, the player's own texts that were moved away, a step that was cut short ("mod=1,replace=0").</summary>
    public class UaMemory { public string before = "", wrote = "", kept = "", todo = null; }

    /// <summary>The Ukrainian translation. Two ways, separate or together: a mod with a language of its own (only in the game with mods), and texts in place of the Russian ones (always).</summary>
    public class Ukrainian
    {
        public const string ModId = "UkrainianLanguage", Mod = "mod", Replace = "replace", HandFont = "UkrainianType";
        const string MarkFile = "launcher-ukrainian.txt", List = "translation.json", Dll = ModId + ".dll";
        readonly Launcher L; public UaRelease News;
        public Ukrainian(Launcher l) { L = l; }

        string ModDir => Path.Combine(L.Mods, ModId);
        string Rus => Path.Combine(L.UserData, "localization_override", "rus");
        string Previous => Path.Combine(L.Off, ".previous");
        string MemoryFile => Path.Combine(L.UserData, "launcher-ukrainian.json");
        string Cache => Path.Combine(Files.Data, "translation");

        // ---------- what is there now ----------
        /// <summary>Always read from the files, not from the settings: the player may have changed them by hand or with another copy of the launcher.</summary>
        /// <summary>Switched only by the two switches, so never shown among the other mods.</summary>
        public static bool Own(string id) => Same(id, ModId) || Same(id, "UkrainianFont");
        public bool HasMod => File.Exists(Path.Combine(ModDir, Dll));
        public bool HasReplace => Ours || LooksUkrainian(Rus);
        public bool Has(string way) => way == Mod ? HasMod : HasReplace;
        bool Ours => File.Exists(Path.Combine(Rus, MarkFile));
        /// <summary>Null: not there, damaged, or made by hand.</summary>
        public UaMark Mark(string way) { var f = Path.Combine(way == Mod ? ModDir : Rus, MarkFile); try { return Has(way) && File.Exists(f) ? Json.Read<UaMark>(File.ReadAllText(f)) : null; } catch { return null; } }
        /// <summary>A replacement made without the launcher.</summary>
        public static bool LooksUkrainian(string dir)
        {
            try { return Directory.Exists(dir) && Directory.GetFiles(dir, "*.json").OrderByDescending(f => new FileInfo(f).Length).Take(3).Any(f => { var s = File.ReadAllText(f); return s.IndexOfAny("іїєґ".ToCharArray()) >= 0 && s.IndexOfAny("ыэъё".ToCharArray()) < 0; }); }
            catch { return false; }
        }
        UaMemory Memory { get { try { return File.Exists(MemoryFile) ? Json.Read<UaMemory>(File.ReadAllText(MemoryFile)) ?? new UaMemory() : new UaMemory(); } catch { return new UaMemory(); } } }
        void Remember(UaMemory m) { Directory.CreateDirectory(L.UserData); var t = MemoryFile + ".new"; File.WriteAllText(t, Json.Write(m)); if (File.Exists(MemoryFile)) File.Replace(t, MemoryFile, null); else File.Move(t, MemoryFile); }
        public bool Broken => Memory.todo != null;

        /// <summary>For the main screen: empty while everything is as it should be.</summary>
        public string State()
        {
            if (Broken) return "Минуле встановлення не завершилося. Лаунчер закінчить його, коли гру буде закрито.";
            if (HasMod && Mark(Mod) == null) return "«Мод» пошкоджено: вимкни й увімкни його.";
            var game = L.GameVersion(); var old = new[] { Mark(Mod), Mark(Replace) }.FirstOrDefault(x => x != null && game != "" && x.game != "" && (string.IsNullOrEmpty(x.build) ? Files.Compare(game, x.game) != 0 : Builds.Pick(new[] { x.build }, game) == null));
            return old == null ? "" : $"Переклад зроблено для гри {old.game}, а в тебе {game}: частина текстів може бути не українською.";
        }

        // ---------- texts from the repository ----------
        /// <summary>Never throws: without a network the last downloaded translation still works.</summary>
        public async Task Look()
        {
            try { var r = Json.Read<UaRelease>(await new Source(L.Home).Text(List)); if (Good(r)) { News = r; return; } }
            catch (Exception e) { Files.Log("translation: " + e.Message); }
            try { var f = Path.Combine(Cache, List); if (News == null && File.Exists(f)) { var r = Json.Read<UaRelease>(File.ReadAllText(f)); if (Good(r)) News = r; } } catch (Exception e) { Files.Log("translation cache: " + e.Message); }
        }
        static bool Good(UaRelease r) => r != null && r.format == 1 && !string.IsNullOrEmpty(r.version) && !string.IsNullOrEmpty(r.sha256) && Files.GoodPath(r.file);

        class Pack { public UaRelease R; public Dictionary<string, Dictionary<string, object>> Texts = new Dictionary<string, Dictionary<string, object>>(); public string Dir, Build = ""; public List<string> Mods = new List<string>(); }
        async Task<Pack> Get(string temp, Action<string, double> say)
        {
            if (News == null) await Look(); if (News == null) throw new Oops("Українського перекладу ще немає в репозиторії, або немає зв'язку з GitHub.");
            Directory.CreateDirectory(Cache); var r = News; var zip = Path.Combine(Cache, "ukrainian.zip"); long done = 0;
            if (!File.Exists(zip) || !Same(Files.Hash(zip), r.sha256))
            {
                var part = zip + ".new"; using (var f = File.Create(part)) await new Source(L.Home).Fetch(r.file, f, n => { done += n; say("Завантажую український переклад", r.size > 0 ? Math.Min(1, (double)done / r.size) : -1); });
                if (!Same(Files.Hash(part), r.sha256)) { File.Delete(part); throw new Oops("Переклад завантажився з помилкою. Нічого не змінено, спробуй ще раз."); }
                File.Delete(zip); File.Move(part, zip); File.WriteAllText(Path.Combine(Cache, List), Json.Write(r));
            }
            var p = new Pack { R = r, Dir = Path.Combine(temp, "pack") }; Launcher.Unzip(zip, p.Dir); var texts = Path.Combine(p.Dir, "texts");
            foreach (var f in Directory.Exists(texts) ? Directory.GetFiles(texts, "*.json") : new string[0])
                try { p.Texts[Path.GetFileNameWithoutExtension(f)] = Json.Map(File.ReadAllText(f)); } catch (Exception e) { throw new Oops($"У перекладі пошкоджено файл {Path.GetFileName(f)}. Нічого не змінено.\n{e.Message}"); }
            var range = Builds.Pick(Builds.In(p.Dir).Concat(new[] { r.game }), L.GameVersion()); var own = range == null || range == r.game ? "" : Path.Combine(p.Dir, Builds.Dir, range, "texts");
            if (own != "" && Directory.Exists(own))
            {
                p.Build = range;
                foreach (var f in Directory.GetFiles(own, "*.json"))
                {
                    var name = Path.GetFileNameWithoutExtension(f); Dictionary<string, object> t; if (!p.Texts.TryGetValue(name, out t) || t == null) p.Texts[name] = t = new Dictionary<string, object>();
                    try { foreach (var x in Json.Map(File.ReadAllText(f))) t[x.Key] = x.Value; } catch (Exception e) { throw new Oops($"У перекладі пошкоджено файл {Path.GetFileName(f)}. Нічого не змінено.\n{e.Message}"); }
                    File.WriteAllText(Path.Combine(texts, name + ".json"), Json.Write(t));
                }
            }
            if (p.Texts.Count == 0 || p.Texts.Values.Any(t => t == null || t.Values.Any(v => !(v is string)))) throw new Oops("У перекладі немає текстів або вони пошкоджені. Нічого не змінено.");
            var mods = Path.Combine(p.Dir, "mods"); if (Directory.Exists(mods)) p.Mods = Directory.GetDirectories(mods).Select(Path.GetFileName).Where(n => Files.GoodId(n) && !Same(n, ModId)).ToList();
            return p;
        }
        static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        // ---------- changing ----------
        /// <summary>The player turns one way on or off; the other stays as it is.</summary>
        public Task Turn(string way, bool on, Action<string, double> say) => way == Mod ? Set(on, null, true, say) : Set(null, on, true, say);

        /// <summary>The game has moved to another version since the translation was put there, so it may need other texts and another library.</summary>
        public bool Moved { get { var game = L.GameVersion(); return game != "" && new[] { Mark(Mod), Mark(Replace) }.Any(x => Moved_(x, game)); } }
        static bool Moved_(UaMark x, string game) { var on = x == null ? "" : string.IsNullOrEmpty(x.on) ? x.game : x.on; return !string.IsNullOrEmpty(on) && game != "" && Files.Compare(on, game) != 0; }

        /// <summary>Ends a step that was cut short; then a newer translation, or a newer launcher with a newer mod, or another version of the game. The language in the game's settings is left alone. True when something was renewed.</summary>
        public async Task<bool> Update(Action<string, double> say)
        {
            var todo = Memory.todo; if (todo != null) { await Set(Part(todo, Mod), Part(todo, Replace), true, say); return true; }
            if (News == null && Moved) await Look(); if (News == null) return false; UaMark a = Mark(Mod), b = Mark(Replace); var game = L.GameVersion(); bool any = L.Set.Update;
            bool mod = a != null && (Moved_(a, game) || any && (Files.Compare(News.version, a.version) > 0 || !Fresh())), replace = b != null && (Moved_(b, game) || any && (Files.Compare(News.version, b.version) > 0 ||
                b.mods?.Contains("UkrainianFont") == true && !Fresh("UkrainianFont")));
            if (!mod && !replace) return false; await Set(mod ? true : (bool?)null, replace ? true : (bool?)null, false, say); return true;
        }
        static bool? Part(string todo, string way) => todo.Contains(way + "=1") ? true : todo.Contains(way + "=0") ? false : (bool?)null;
        bool Fresh(string id = ModId) {
            string file = Path.Combine(L.Mods, id, id + ".dll");
            if (!File.Exists(file)) return false;
            using (var a = typeof(Launcher).Assembly.GetManifestResourceStream(L.Library(id))) using (var b = new MemoryStream()) { a.CopyTo(b); return b.ToArray().SequenceEqual(File.ReadAllBytes(file)); } }

        /// <summary>true: put there or renew, false: take away, null: leave alone.</summary>
        async Task Set(bool? mod, bool? replace, bool language, Action<string, double> say)
        {
            L.Ready(); var temp = Path.Combine(L.Off, ".ukrainian"); var userTemp = Path.Combine(L.UserData, ".ukrainian-launcher"); // each on the disk of its target, so that a move is a rename
            Clean(temp, userTemp); Directory.CreateDirectory(temp); Directory.CreateDirectory(userTemp);
            try
            {
                var p = mod == true || replace == true ? await Get(temp, say) : null; L.Ready();
                var mark = Mark(Replace); var memory = Memory; bool ours = Ours, manual = !ours && LooksUkrainian(Rus), hadMod = HasMod, had = hadMod || ours || manual;
                if (memory.todo == null && !had) { memory.before = Language() ?? "eng"; memory.kept = ""; }
                if (memory.before == "" || memory.before == "ukr") memory.before = "eng";
                if (memory.todo == null && manual && !hadMod) { memory.before = "eng"; memory.kept = ""; } // under a hand-made replacement the Russian choice meant Ukrainian
                bool free = Free(Language(), memory);
                // everything new is made first, then renamed into place; an error puts all of it back
                var moves = new List<string[]>(); var stamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
                if (mod != null && Directory.Exists(ModDir)) moves.Add(new[] { ModDir, Path.Combine(temp, "old-mod") });
                if (replace != null) foreach (var id in mark?.mods ?? new List<string>()) if (Files.GoodId(id) && Directory.Exists(Path.Combine(L.Mods, id))) moves.Add(new[] { Path.Combine(L.Mods, id), Path.Combine(temp, "old-" + id) });
                if (replace != null && Directory.Exists(Path.Combine(L.Mods, HandFont)) && moves.All(m => m[0] != Path.Combine(L.Mods, HandFont))) moves.Add(new[] { Path.Combine(L.Mods, HandFont), Path.Combine(temp, "old-" + HandFont) }); // it does the same as our font mod; a copy stays in Previous
                bool away = false;
                if (replace == null) { }
                else if (ours) { moves.Add(new[] { Rus, Path.Combine(userTemp, "old") }); away = true; }
                else if (manual) { moves.Add(new[] { Rus, Path.Combine(L.UserData, "rus-ukrainian-" + stamp) }); away = true; } // the player's own files stay as a copy
                else if (replace == true && Directory.Exists(Rus)) { memory.kept = "rus-before-" + stamp; moves.Add(new[] { Rus, Path.Combine(L.UserData, memory.kept) }); away = true; }
                var new_ = new UaMark { version = p?.R.version, game = p == null ? null : p.Build == "" ? p.R.game : Builds.From(p.Build), build = p?.Build, on = L.GameVersion() };
                if (mod == true)
                {
                    var d = Path.Combine(temp, "new-mod"); Directory.CreateDirectory(d); L.Helper(ModId, d); Launcher.Embedded("VatraSlab-LICENSE.txt", d); License(p, d);
                    File.WriteAllText(Path.Combine(d, "texts.ua"), Json.Write(p.Texts)); File.WriteAllText(Path.Combine(d, MarkFile), Json.Write(new_)); moves.Add(new[] { d, ModDir });
                }
                if (replace == true)
                {
                    if (!p.Mods.Any(id => Same(id, "UkrainianFont"))) p.Mods.Add("UkrainianFont");
                    foreach (var id in p.Mods)
                    {
                        // Keep both translation modes in sync even with a cached text archive.
                        if (Same(id, "UkrainianFont"))
                        {
                            var folder = Path.Combine(p.Dir, "mods", id);
                            Directory.CreateDirectory(folder);
                            Launcher.Embedded("VatraSlab-LICENSE.txt", folder);
                            L.Helper(id, folder);
                        }
                        var there = Path.Combine(L.Mods, id); if (Directory.Exists(there) && moves.All(m => m[0] != there)) moves.Add(new[] { there, Path.Combine(temp, "old-" + id) });
                        moves.Add(new[] { Path.Combine(p.Dir, "mods", id), there }); new_.mods.Add(id);
                    }
                    var d = Path.Combine(userTemp, "new"); Directory.CreateDirectory(d); License(p, d);
                    foreach (var f in Directory.GetFiles(Path.Combine(p.Dir, "texts"), "*.json")) File.Copy(f, Path.Combine(d, Path.GetFileName(f)));
                    File.WriteAllText(Path.Combine(d, MarkFile), Json.Write(new_)); moves.Add(new[] { d, Rus });
                }
                else if (replace == false && memory.kept != "" && Files.GoodId(memory.kept) && Directory.Exists(Path.Combine(L.UserData, memory.kept)) && (away || !Directory.Exists(Rus))) moves.Add(new[] { Path.Combine(L.UserData, memory.kept), Rus });

                say(p == null ? "Прибираю переклад" : "Встановлюю переклад", 1); memory.todo = string.Join(",", new[] { mod == null ? null : "mod=" + (mod == true ? 1 : 0), replace == null ? null : "replace=" + (replace == true ? 1 : 0) }.Where(x => x != null)); Remember(memory); var made = new Stack<string[]>();
                try { foreach (var m in moves) { Directory.CreateDirectory(Path.GetDirectoryName(m[1])); Directory.Move(m[0], m[1]); made.Push(m); } }
                catch
                {
                    while (made.Count > 0) { var m = made.Pop(); Directory.Move(m[1], m[0]); }
                    memory.todo = null; Remember(memory); throw;
                }
                foreach (var d in Directory.GetDirectories(temp, "old-*")) // the last mods can be got back
                {
                    var name = Path.GetFileName(d).Substring(4); var to = Path.Combine(Previous, name == "mod" ? ModId : name); Directory.CreateDirectory(Previous);
                    if (Directory.Exists(to)) Directory.Delete(to, true); Directory.Move(d, to);
                }
                if (replace == false) memory.kept = ""; memory.todo = null;
                if (language && (free || mod == true || replace == true)) { memory.wrote = Want(false, memory); Speak(memory.wrote); }
                if (!HasMod && !HasReplace) memory = new UaMemory(); Remember(memory); Files.Log($"translation: mod {HasMod}, replacement {HasReplace}, {p?.R.version} {p?.Build}");
            }
            finally { try { Clean(temp, userTemp); } catch (Exception e) { Files.Log("translation temp: " + e.Message); } }
        }
        static void Clean(params string[] dirs) { foreach (var d in dirs) if (Directory.Exists(d)) Directory.Delete(d, true); }
        static void License(Pack p, string to) { var f = Path.Combine(p.Dir, "LICENSE.txt"); if (File.Exists(f)) File.Copy(f, Path.Combine(to, "LICENSE.txt")); }

        // ---------- the game's language ----------
        static readonly Regex Field = new Regex("(\"language\"\\s*:\\s*)(null|\"([^\"]*)\")");
        IEnumerable<string> SettingFiles() => Directory.Exists(L.Saves) ? Directory.GetDirectories(L.Saves).Select(d => Path.Combine(d, "settings.save")).Where(File.Exists).OrderByDescending(File.GetLastWriteTime) : Enumerable.Empty<string>();
        public string Language() { var f = SettingFiles().FirstOrDefault(); if (f == null) return null; var m = Field.Match(File.ReadAllText(f)); return m.Success && m.Groups[3].Value != "" ? m.Groups[3].Value : null; }
        /// <summary>Changes one word in the game's settings; the former file goes to LauncherData\backups\settings. A failure only means that the player picks the language in the game.</summary>
        void Speak(string code)
        {
            foreach (var f in SettingFiles())
                try
                {
                    var s = File.ReadAllText(f); var n = Field.Replace(s, m => m.Groups[1].Value + "\"" + code + "\"", 1); if (n == s) continue;
                    var keep = Path.Combine(L.Backups, "settings"); Directory.CreateDirectory(keep); File.Copy(f, Path.Combine(keep, $"{DateTime.Now:yyyy-MM-dd_HH-mm-ss-fff}-{Path.GetFileName(Path.GetDirectoryName(f))}.save"), true);
                    foreach (var old in Directory.GetFiles(keep, "*.save").OrderByDescending(x => x).Skip(20)) File.Delete(old);
                    File.WriteAllText(f + ".new", n, new UTF8Encoding(false)); File.Replace(f + ".new", f, null); Files.Log("language " + code);
                }
                catch (Exception e) { Files.Log("language: " + e.Message); }
        }
        /// <summary>The language for a start with or without mods. Without mods the mod's language does not exist.</summary>
        string Want(bool clean, UaMemory m) => HasMod && !clean ? "ukr" : HasReplace ? "rus" : m.before == "" || m.before == "ukr" ? "eng" : m.before;
        /// <summary>The launcher may change the language only from Ukrainian or from what it wrote itself. Anything else is the player's own choice in the game.</summary>
        bool Free(string now, UaMemory m) => now == null || now == "ukr" || now == m.wrote || now == "rus" && HasReplace;
        /// <summary>Right before the game starts.</summary>
        public void Starting(bool clean)
        {
            if (Broken || !HasMod && !HasReplace) return; var m = Memory; var now = Language(); if (!Free(now, m)) return;
            var want = Want(clean, m); if (want != now) Speak(want); if (m.wrote != want) { m.wrote = want; Remember(m); }
        }
    }
}
