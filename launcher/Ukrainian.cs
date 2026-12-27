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
    /// <summary>translation.json in the launcher's repository: the newest Ukrainian texts. The archive holds texts/*.json, one flat table per file, and may hold mods/(id)/, needed only by the replacement.</summary>
    public class UaRelease { public int format = 1; public string version = "", game = "", file = "", sha256 = "", author = "", link = ""; public long size; }
    /// <summary>Lies beside the installed texts, in either way: what the launcher has put there.</summary>
    public class UaMark { public string version = "", game = ""; public List<string> mods = new List<string>(); }
    /// <summary>In the game's data folder, so that every copy of the launcher sees the same: the language before the translation, the player's own texts that were moved away, and a step that was cut short.</summary>
    public class UaMemory { public string before = "", kept = "", todo = null; public bool back; }

    /// <summary>The Ukrainian translation in one of two ways: a mod with a language of its own, or texts in place of the Russian ones.</summary>
    public class Ukrainian
    {
        public const string ModId = "UkrainianLanguage", Off = "", Mod = "mod", Replace = "replace";
        const string MarkFile = "launcher-ukrainian.txt", List = "translation.json", Dll = ModId + ".dll", Manifest = ModId + ".json";
        readonly Launcher L; public UaRelease News;
        public Ukrainian(Launcher l) { L = l; }

        string ModDir => Path.Combine(L.Mods, ModId);
        string Rus => Path.Combine(L.UserData, "localization_override", "rus");
        string Previous => Path.Combine(L.Off, ".previous");
        string MemoryFile => Path.Combine(L.UserData, "launcher-ukrainian.json");
        string Cache => Path.Combine(Files.Data, "translation");

        // ---------- what is there now ----------
        /// <summary>Always read from the files, not from the settings: the player may have changed them by hand or with another copy of the launcher.</summary>
        public string Way => File.Exists(Path.Combine(ModDir, Dll)) ? Mod : ReplacedNow ? Replace : Off;
        bool ReplacedNow => File.Exists(Path.Combine(Rus, MarkFile)) || LooksUkrainian(Rus);
        public UaMark Mark
        {
            get { var way = Way; var f = Path.Combine(way == Mod ? ModDir : Rus, MarkFile); try { return way != Off && File.Exists(f) ? Json.Read<UaMark>(File.ReadAllText(f)) : null; } catch { return null; } }
        }
        /// <summary>A replacement made without the launcher.</summary>
        public static bool LooksUkrainian(string dir)
        {
            try { return Directory.Exists(dir) && Directory.GetFiles(dir, "*.json").OrderByDescending(f => new FileInfo(f).Length).Take(3).Any(f => { var s = File.ReadAllText(f); return s.IndexOfAny("іїєґ".ToCharArray()) >= 0 && s.IndexOfAny("ыэъё".ToCharArray()) < 0; }); }
            catch { return false; }
        }
        UaMemory Memory { get { try { return File.Exists(MemoryFile) ? Json.Read<UaMemory>(File.ReadAllText(MemoryFile)) ?? new UaMemory() : new UaMemory(); } catch { return new UaMemory(); } } }
        void Remember(UaMemory m) { Directory.CreateDirectory(L.UserData); var t = MemoryFile + ".new"; File.WriteAllText(t, Json.Write(m)); if (File.Exists(MemoryFile)) File.Replace(t, MemoryFile, null); else File.Move(t, MemoryFile); }
        public bool Broken => Memory.todo != null;

        /// <summary>Nothing to do: this way is in place, made by the launcher, and the game speaks it.</summary>
        public bool Stands(string way) { if (Broken || Way != way) return false; var l = Language(); return way == Off || Mark != null && (l == null || l == (way == Mod ? "ukr" : "rus")); }
        /// <summary>One line for the page.</summary>
        public string State()
        {
            var way = Way; var m = Mark; if (Broken) return "Минуле встановлення не завершилося. Вибери варіант ще раз.";
            if (way == Off) return News == null ? "Зараз вимкнено." : $"Зараз вимкнено. Є переклад {News.version}.";
            if (m == null) return way == Replace ? "Зараз стоїть заміна, зроблена вручну. Лаунчер її не оновлює, доки ти не вибереш варіант." : "Файли перекладу пошкоджено. Вибери варіант ще раз.";
            var s = $"Встановлено переклад {m.version}" + (News != null && Files.Compare(News.version, m.version) > 0 ? $", є {News.version}." : "."); var game = L.GameVersion();
            if (game != "" && m.game != "" && Files.Compare(game, m.game) != 0) s += $" Його зроблено для гри {m.game}, а в тебе {game}: частина текстів може бути {(way == Mod ? "англійською" : "російською")} або застарілою.";
            return s;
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

        class Pack { public UaRelease R; public Dictionary<string, Dictionary<string, object>> Texts = new Dictionary<string, Dictionary<string, object>>(); public string Dir; public List<string> Mods = new List<string>(); }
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
            if (p.Texts.Count == 0 || p.Texts.Values.Any(t => t == null || t.Values.Any(v => !(v is string)))) throw new Oops("У перекладі немає текстів або вони пошкоджені. Нічого не змінено.");
            var mods = Path.Combine(p.Dir, "mods"); if (Directory.Exists(mods)) p.Mods = Directory.GetDirectories(mods).Select(Path.GetFileName).Where(n => Files.GoodId(n) && !Same(n, ModId)).ToList();
            return p;
        }
        static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        // ---------- changing ----------
        /// <summary>The player has picked a way. The game's language follows.</summary>
        public Task Choose(string way, Action<string, double> say) => Set(way, true, say);

        /// <summary>A newer translation, or a newer launcher with a newer mod: the same way again, the language in the game's settings is left alone. True when something was renewed.</summary>
        public async Task<bool> Update(Action<string, double> say)
        {
            var m = Mark; if (m == null || News == null || Broken) return false;
            if (Files.Compare(News.version, m.version) <= 0 && (Way != Mod || Fresh())) return false;
            await Set(Way, false, say); return true;
        }
        bool Fresh() { using (var a = typeof(Launcher).Assembly.GetManifestResourceStream(Dll)) using (var b = new MemoryStream()) { a.CopyTo(b); return b.ToArray().SequenceEqual(File.ReadAllBytes(Path.Combine(ModDir, Dll))); } }

        async Task Set(string way, bool language, Action<string, double> say)
        {
            L.Ready(); var temp = Path.Combine(L.Off, ".ukrainian"); var userTemp = Path.Combine(L.UserData, ".ukrainian-launcher"); // each on the disk of its target, so that a move is a rename
            Clean(temp, userTemp);
            try
            {
                var p = way == Off ? null : await Get(temp, say); L.Ready();
                string was = Way; var mark = Mark; var memory = Memory; bool ours = File.Exists(Path.Combine(Rus, MarkFile)), manual = !ours && LooksUkrainian(Rus);
                if (memory.todo == null && was == Off) { memory.before = Language() ?? "eng"; memory.kept = ""; }
                if (memory.todo == null && was != Off && mark == null) { memory.before = "eng"; memory.kept = ""; } // under a hand-made replacement the Russian choice meant Ukrainian
                // everything new is made first, then renamed into place; an error puts all of it back
                var moves = new List<string[]>(); var stamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
                if (Directory.Exists(ModDir)) moves.Add(new[] { ModDir, Path.Combine(temp, "old-mod") });
                foreach (var id in mark?.mods ?? new List<string>()) if (Files.GoodId(id) && Directory.Exists(Path.Combine(L.Mods, id))) moves.Add(new[] { Path.Combine(L.Mods, id), Path.Combine(temp, "old-" + id) });
                bool away = false;
                if (ours) { moves.Add(new[] { Rus, Path.Combine(userTemp, "old") }); away = true; }
                else if (manual) { moves.Add(new[] { Rus, Path.Combine(L.UserData, "rus-ukrainian-" + stamp) }); away = true; } // the player's own files stay as a copy
                else if (way == Replace && Directory.Exists(Rus)) { memory.kept = "rus-before-" + stamp; moves.Add(new[] { Rus, Path.Combine(L.UserData, memory.kept) }); away = true; }
                var new_ = new UaMark { version = p?.R.version, game = p?.R.game };
                if (way == Mod)
                {
                    var d = Path.Combine(temp, "new-mod"); Directory.CreateDirectory(d); Launcher.Embedded(Dll, d); Launcher.Embedded(Manifest, d); License(p, d);
                    File.WriteAllText(Path.Combine(d, "texts.ua"), Json.Write(p.Texts)); File.WriteAllText(Path.Combine(d, MarkFile), Json.Write(new_)); moves.Add(new[] { d, ModDir });
                }
                if (way == Replace)
                {
                    foreach (var id in p.Mods)
                    {
                        var there = Path.Combine(L.Mods, id); if (Directory.Exists(there) && moves.All(m => m[0] != there)) moves.Add(new[] { there, Path.Combine(temp, "old-" + id) });
                        moves.Add(new[] { Path.Combine(p.Dir, "mods", id), there }); new_.mods.Add(id);
                    }
                    var d = Path.Combine(userTemp, "new"); Directory.CreateDirectory(d); License(p, d);
                    foreach (var f in Directory.GetFiles(Path.Combine(p.Dir, "texts"), "*.json")) File.Copy(f, Path.Combine(d, Path.GetFileName(f)));
                    File.WriteAllText(Path.Combine(d, MarkFile), Json.Write(new_)); moves.Add(new[] { d, Rus });
                }
                else if (memory.kept != "" && Files.GoodId(memory.kept) && Directory.Exists(Path.Combine(L.UserData, memory.kept)) && (away || !Directory.Exists(Rus))) moves.Add(new[] { Path.Combine(L.UserData, memory.kept), Rus });

                say(way == Off ? "Прибираю переклад" : "Встановлюю переклад", 1); memory.todo = way; Remember(memory); var made = new Stack<string[]>();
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
                if (language) { var now = Language(); if (way != Off) Speak(way == Mod ? "ukr" : "rus"); else if (was == Mod && now == "ukr" || was == Replace && now == "rus") Speak(memory.before == "" || memory.before == "ukr" ? "eng" : memory.before); }
                if (way == Off) { memory.before = memory.kept = ""; } memory.todo = null; memory.back = false; Remember(memory); Files.Log($"translation: {(was == "" ? "off" : was)} -> {(way == "" ? "off" : way)} {p?.R.version}");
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
        /// <summary>The game without mods does not know the mod's language and writes English into its settings. The next start with mods brings Ukrainian back.</summary>
        public void Starting(bool clean)
        {
            if (Way != Mod) return; var m = Memory; var now = Language();
            if (clean) { if (now != "ukr") return; m.back = true; Remember(m); }
            else if (m.back) { if (now == "eng") Speak("ukr"); m.back = false; Remember(m); }
        }
    }
}
