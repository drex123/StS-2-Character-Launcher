using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Sts2Launcher
{
    /// <summary>
    /// One mod for several versions of the game: the stable one and the beta need different libraries, the rest of the mod is common.
    /// The mod's folder holds builds\(from)\ or builds\(from)-(below)\, for example builds\0.111.1-0.113.0\Kotlyar.dll. The launcher copies
    /// the files of the suitable one beside the manifest and writes its first game version there. As downloaded, the newest one is in place.
    /// </summary>
    public static class Builds
    {
        public const string Dir = "builds";
        const string Number = @"\d+(?:\.\d+){1,3}";
        static readonly Regex Name = new Regex($"^({Number})(?:-({Number}))?$");

        public static bool Good(string range) => range != null && Name.IsMatch(range);
        public static string From(string range) => Name.Match(range).Groups[1].Value;
        static string Below(string range) => Name.Match(range).Groups[2].Value;
        static IEnumerable<string> Sorted(IEnumerable<string> ranges) => ranges.Where(Good).OrderBy(r => r, Comparer<string>.Create((a, b) => Files.Compare(From(a), From(b))));
        public static List<string> In(string mod)
        {
            var d = Path.Combine(mod, Dir); return Directory.Exists(d) ? Sorted(Directory.GetDirectories(d).Select(Path.GetFileName)).ToList() : new List<string>();
        }
        /// <summary>The build for this game; null when there is none. An unknown game counts as the newest.</summary>
        public static string Pick(IEnumerable<string> ranges, string game)
        {
            var all = Sorted(ranges).ToList(); if (game == "") return all.LastOrDefault();
            return all.LastOrDefault(r => Files.Compare(game, From(r)) >= 0 && (Below(r) == "" || Files.Compare(game, Below(r)) < 0));
        }
        /// <summary>"0.111.1 (до 0.113.0) або 0.115.0 чи новіша"</summary>
        public static string Words(IEnumerable<string> ranges) => string.Join(" або ", Sorted(ranges).Select(r => Below(r) == "" ? From(r) + " чи новіша" : $"{From(r)} (до {Below(r)})"));

        /// <summary>Puts the build for this game in place. Without a suitable one the newest stays: the game then says itself that it is too old. True when something changed.</summary>
        public static bool Use(string mod, string id, string game)
        {
            var all = In(mod); if (all.Count == 0) return false;
            var range = Pick(all, game) ?? all.Last(); var from = Path.Combine(mod, Dir, range); bool changed = false;
            foreach (var f in Directory.GetFiles(from))
            {
                var to = Path.Combine(mod, Path.GetFileName(f)); if (File.Exists(to) && new FileInfo(to).Length == new FileInfo(f).Length && Files.Hash(to) == Files.Hash(f)) continue;
                File.Copy(f, to + ".new", true); File.Delete(to); File.Move(to + ".new", to); changed = true;
            }
            return Ask(Path.Combine(mod, id + ".json"), range) || changed;
        }
        /// <summary>Writes the first game version of this build into the manifest: the game itself checks it.</summary>
        public static bool Ask(string manifest, string range)
        {
            if (!File.Exists(manifest)) return false;
            var text = File.ReadAllText(manifest); var next = Regex.Replace(text, "(\"min_game_version\"\\s*:\\s*\")[^\"]*\"", m => m.Groups[1].Value + From(range) + "\"");
            if (next == text) return false;
            File.WriteAllText(manifest, next); return true;
        }
    }
}
