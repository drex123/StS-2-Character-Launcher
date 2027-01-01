using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace Sts2Launcher
{
    public static class Defaults { public static readonly string[] Repos = { "drex123/StS-2-Character-Launcher", "bioharlok-maker/StS2-char" }; }

    /// <summary>Adds a character (or its new version) to a local copy of the repository.</summary>
    public static class Publish
    {
        const int Part = 45 * 1024 * 1024; // GitHub refuses files over 100 MB

        public static Hero Add(string modDir, string image, string name, string description, string repo)
        {
            if (!Directory.Exists(modDir)) throw new Oops("Теку мода не знайдено.");
            if (!Directory.Exists(repo)) throw new Oops("Теку репозиторію не знайдено.");
            Dictionary<string, object> man = null; string id = null;
            foreach (var f in Directory.GetFiles(modDir, "*.json"))
            {
                Dictionary<string, object> m; try { m = Json.Map(File.ReadAllText(f)); } catch { continue; }
                if (m.ContainsKey("id") && m.ContainsKey("version")) { man = m; id = m["id"] as string; break; }
            }
            if (man == null) throw new Oops("У теці мода немає файла .json з полями id та version.");
            if (!Files.GoodId(id)) throw new Oops("Ідентифікатор мода може містити лише латинські літери, цифри, «_» та «-».");
            if (!File.Exists(Path.Combine(modDir, id + ".json"))) throw new Oops($"Файл опису мода має називатися {id}.json.");
            var builds = Builds.In(modDir); if (builds.Count > 0 && Builds.Use(modDir, id, "")) man = Json.Map(File.ReadAllText(Path.Combine(modDir, id + ".json"))); // older launchers install what lies beside the manifest: the newest
            Func<string, string> get = k => man.ContainsKey(k) ? man[k] as string ?? "" : "";
            var version = get("version"); if (!Files.GoodPath(version)) throw new Oops("Неправильний номер версії: " + version);
            var dir = Path.Combine(repo, "characters", id); Directory.CreateDirectory(dir); var info = Path.Combine(dir, "character.json");
            var old = File.Exists(info) ? Json.Read<Hero>(File.ReadAllText(info)) : null;
            if (old != null && Files.Compare(version, old.version) < 0) throw new Oops($"У репозиторії вже є новіша версія: {old.version}.");

            var temp = Path.Combine(Path.GetTempPath(), "sts2-" + Guid.NewGuid().ToString("N") + ".zip");
            try
            {
                ZipFile.CreateFromDirectory(modDir, temp, CompressionLevel.Optimal, false, Encoding.UTF8);
                var h = new Hero
                {
                    id = id, version = version, author = get("author"), min_game_version = get("min_game_version"), character_id = string.IsNullOrEmpty(old?.character_id) ? id.ToUpperInvariant() : old.character_id,
                    name = name != "" ? name : get("name") != "" ? get("name") : id, description = description != "" ? description : old != null ? old.description : get("description"),
                    sha256 = Files.Hash(temp), size = new FileInfo(temp).Length, image = old?.image ?? "", replaces = old?.replaces ?? new List<string>(), builds = builds, gallery = old?.gallery
                };
                foreach (var f in Directory.GetFiles(dir, id + "-*.zip.*")) File.Delete(f); // parts of the previous version, git keeps them in its history
                using (var from = File.OpenRead(temp))
                {
                    var buf = new byte[Part]; int n, i = 0;
                    while ((n = Fill(from, buf)) > 0)
                    {
                        var file = $"{id}-{version}.zip.{++i:000}"; using (var to = File.Create(Path.Combine(dir, file))) to.Write(buf, 0, n);
                        h.parts.Add($"characters/{id}/{file}");
                    }
                }
                if (!string.IsNullOrEmpty(image) && File.Exists(image))
                {
                    var file = "preview" + Path.GetExtension(image).ToLowerInvariant(); var to = Path.Combine(dir, file);
                    if (!string.Equals(Path.GetFullPath(image), Path.GetFullPath(to), StringComparison.OrdinalIgnoreCase)) File.Copy(image, to, true);
                    h.image = $"characters/{id}/{file}";
                }
                File.WriteAllText(info, Json.Write(h)); Rebuild(repo); return h;
            }
            finally { File.Delete(temp); }
        }
        /// <summary>The working copy of a repository: the folder the person already uses for it, else one kept by the launcher.</summary>
        public static string Copy(string repo, string known)
        {
            var link = new Source(repo).Link; if (link == "") { if (Directory.Exists(repo)) return repo; throw new Oops("Викладати можна лише в репозиторій GitHub."); }
            Func<string, bool> fits = d => Directory.Exists(Path.Combine(d, ".git")) && string.Equals(TryGit(d, "remote get-url origin").Trim().Replace(".git", ""), link, StringComparison.OrdinalIgnoreCase);
            var dir = known;
            if (string.IsNullOrEmpty(dir) || !fits(dir))
            {
                dir = Path.Combine(Files.Data, "repos", link.Substring("https://github.com/".Length).Replace('/', '_'));
                if (!fits(dir)) { Directory.CreateDirectory(Path.GetDirectoryName(dir)); Git(Files.Data, $"clone --depth 1 {link}.git \"{dir}\""); return dir; }
            }
            if (Git(dir, "ls-remote --heads origin").Trim() != "") Git(dir, "pull --ff-only origin HEAD");
            return dir;
        }
        static int Fill(Stream s, byte[] b) { int t = 0, n; while (t < b.Length && (n = s.Read(b, t, b.Length - t)) > 0) t += n; return t; }

        /// <summary>catalog.json and the table in README.md always come from the character folders.</summary>
        public static Catalog Rebuild(string repo)
        {
            var c = new Catalog();
            foreach (var f in Directory.GetDirectories(Path.Combine(repo, "characters")).OrderBy(d => d).Select(d => Path.Combine(d, "character.json")).Where(File.Exists)) c.characters.Add(Json.Read<Hero>(File.ReadAllText(f)));
            File.WriteAllText(Path.Combine(repo, "catalog.json"), Json.Write(c));
            var readme = Path.Combine(repo, "README.md"); const string a = "<!-- characters -->", b = "<!-- /characters -->";
            if (File.Exists(readme))
            {
                var t = File.ReadAllText(readme); int i = t.IndexOf(a), j = t.IndexOf(b);
                if (i >= 0 && j > i)
                {
                    Func<string, string> cell = s => (s ?? "").Replace("|", "\\|").Replace("\r", "").Replace("\n", " ");
                    var rows = string.Concat(c.characters.Select(h => $"| {(h.image != "" ? $"<img src=\"{h.image}\" width=\"220\">" : "")} | **{cell(h.name)}** | {h.version} | {cell(h.description)} |\n"));
                    File.WriteAllText(readme, t.Substring(0, i) + a + "\n| | Персонаж | Версія | Опис |\n|---|---|---|---|\n" + rows + t.Substring(j));
                }
            }
            return c;
        }

        public static void Push(string repo, string message)
        {
            if (!Directory.Exists(Path.Combine(repo, ".git"))) throw new Oops("Ця тека не є копією репозиторію Git. Файли підготовлено, але не надіслано.");
            Git(repo, "add -A -- characters catalog.json" + (File.Exists(Path.Combine(repo, "README.md")) ? " README.md" : ""));
            if (Git(repo, "diff --cached --name-only").Trim() != "")
            {
                var owner = System.Text.RegularExpressions.Regex.Match(TryGit(repo, "remote get-url origin"), @"github\.com[/:]([\w-]+)/").Groups[1].Value; var who = "";
                if (TryGit(repo, "config user.email").Trim() == "") { if (!Files.GoodId(owner)) owner = "sts2-launcher"; who = $"-c user.name={owner} -c user.email={owner}@users.noreply.github.com "; }
                Git(repo, who + "commit -m \"" + message.Replace("\"", "'") + "\"");
            }
            Git(repo, "push -u origin HEAD");
        }
        static string TryGit(string repo, string args) { try { return Git(repo, args); } catch (Oops) { return ""; } }
        static string Git(string repo, string args)
        {
            var p = new Process { StartInfo = new ProcessStartInfo("git", args) { WorkingDirectory = repo, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8 } };
            try { p.Start(); } catch (System.ComponentModel.Win32Exception) { throw new Oops("Не знайдено програму Git. Встанови її з git-scm.com."); }
            var err = p.StandardError.ReadToEndAsync(); var o = p.StandardOutput.ReadToEnd(); p.WaitForExit(); Files.Log("git " + args + " -> " + p.ExitCode);
            if (p.ExitCode != 0) { Files.Log(err.Result); throw new Oops("Git повідомив про помилку:\n" + err.Result.Trim()); }
            return o;
        }
    }
}
