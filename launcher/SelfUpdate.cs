using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

namespace Sts2Launcher
{
    /// <summary>launcher.json in the repository: which launcher lies next to it.</summary>
    public class Release { public string version = "", file = "", sha256 = ""; public long size; }

    /// <summary>The launcher replaces its own file. Windows lets a running program be renamed, not overwritten.</summary>
    public static class SelfUpdate
    {
        const string List = "launcher.json", Name = "STS2-Launcher.exe";
        public static string Exe => Assembly.GetExecutingAssembly().Location;
        public static string Current => Assembly.GetExecutingAssembly().GetName().Version.ToString(3);
        static string Old => Exe + ".old";

        /// <summary>The newer launcher, or null. Never throws: no network is not a problem for the person.</summary>
        public static async Task<Release> Look(string repo)
        {
            try
            {
                var r = Json.Read<Release>(await new Source(repo).Text(List)); Version v;
                if (r == null || !Files.GoodPath(r.file) || !Version.TryParse(r.version, out v)) return null;
                return Files.Compare(r.version, Current) > 0 ? r : null;
            }
            catch (Exception e) { Files.Log("launcher check: " + e.Message); return null; }
        }

        /// <summary>Downloads, checks and puts the new file in place. If anything fails, the present one stays.</summary>
        public static async Task Install(string repo, Release r, Action<string, double> say)
        {
            var fresh = Exe + ".new"; long done = 0;
            try
            {
                using (var f = File.Create(fresh)) await new Source(repo).Fetch(r.file, f, n => { done += n; say("Оновлюю лаунчер до " + r.version + "…", r.size > 0 ? Math.Min(1, (double)done / r.size) : -1); });
                if (!string.Equals(await Task.Run(() => Files.Hash(fresh)), r.sha256, StringComparison.OrdinalIgnoreCase)) throw new Oops("Нова версія лаунчера завантажилася з помилкою. Працює поточна, спробуй пізніше.");
                if (Files.Compare(AssemblyName.GetAssemblyName(fresh).Version.ToString(3), r.version) != 0) throw new Oops("У репозиторії лежить не та версія лаунчера. Працює поточна.");
                if (File.Exists(Old)) File.Delete(Old);
                File.Move(Exe, Old);
                try { File.Move(fresh, Exe); } catch { File.Move(Old, Exe); throw; }
                Files.Log($"launcher {Current} -> {r.version}");
            }
            catch (UnauthorizedAccessException) { throw new Oops("Лаунчер не може оновити себе в цій теці: немає права запису. Перенеси його, наприклад, у «Документи»."); }
            finally { try { if (File.Exists(fresh)) File.Delete(fresh); } catch (Exception e) { Files.Log("launcher temp: " + e.Message); } }
        }
        public static void Restart() => Process.Start(new ProcessStartInfo(Exe, "--updated") { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(Exe) });

        /// <summary>The previous file can go once its process has ended.</summary>
        public static void Clean() => Task.Run(() =>
        {
            for (int i = 0; i < 20 && File.Exists(Old); i++) try { File.Delete(Old); } catch { Thread.Sleep(500); }
        });

        /// <summary>--release: puts this launcher into the repository folder together with launcher.json.</summary>
        public static void Publish(string repo)
        {
            var to = Path.Combine(repo, Name); if (!string.Equals(Path.GetFullPath(to), Path.GetFullPath(Exe), StringComparison.OrdinalIgnoreCase)) File.Copy(Exe, to, true);
            File.WriteAllText(Path.Combine(repo, List), Json.Write(new Release { version = Current, file = Name, sha256 = Files.Hash(to), size = new FileInfo(to).Length }));
        }
    }
}
