using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Sts2Launcher
{
    /// <summary>
    /// Runs the game's engine where the person never sees it: no Steam, no sound, no window. It gets a private folder instead of %APPDATA%,
    /// so the player's saves and settings are never opened for writing. The engine ends together with the launcher, whatever happens.
    /// </summary>
    public static class Quiet
    {
        static string UserData => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SlayTheSpire2");

        /// <summary>A copy of the player's settings (language, mods) and of the translation, silent and without any saves.</summary>
        static string Private(ICollection<string> mods)
        {
            var root = Path.Combine(Path.GetTempPath(), "sts2-read-" + Guid.NewGuid().ToString("N").Substring(0, 10)); var user = Path.Combine(root, "SlayTheSpire2");
            var files = new List<string>();
            foreach (var kind in new[] { "steam", "default" })
            {
                var d = Path.Combine(UserData, kind); if (!Directory.Exists(d)) continue;
                files.AddRange(Directory.GetDirectories(d).Select(x => Path.Combine(x, "settings.save")).Where(File.Exists).OrderByDescending(File.GetLastWriteTimeUtc));
            }
            Dictionary<string, object> s = null;
            foreach (var f in files) try { s = Json.Read<Dictionary<string, object>>(File.ReadAllText(f)); if (s != null) break; } catch (Exception e) { Files.Log("settings for reading: " + e.Message); }
            s = s ?? new Dictionary<string, object> { { "schema_version", 8 } };
            foreach (var k in new[] { "volume_master", "volume_bgm", "volume_sfx", "volume_ambience" }) s[k] = 0;
            s["seen_ea_disclaimer"] = s["skip_intro_logo"] = true; s["fullscreen"] = s["limit_fps_in_background"] = false; s["vsync"] = "off"; s["fps_limit"] = 500;
            var list = new List<object>(); object ms, ml; var old = s.TryGetValue("mod_settings", out ms) ? ms as Dictionary<string, object> : null;
            if (old != null && old.TryGetValue("mod_list", out ml) && ml is IEnumerable all)
                foreach (var m in all.OfType<Dictionary<string, object>>()) { object id; if (m.TryGetValue("id", out id) && !mods.Contains(id as string)) list.Add(m); }
            s["mod_settings"] = new Dictionary<string, object> { { "mods_enabled", true }, { "mod_list", list } };
            var home = Path.Combine(user, "default", "1"); Directory.CreateDirectory(home); File.WriteAllText(Path.Combine(home, "settings.save"), Json.Write(s), new UTF8Encoding(false));
            var words = Path.Combine(UserData, "localization_override");
            if (Directory.Exists(words)) foreach (var f in Directory.GetFiles(words, "*", SearchOption.AllDirectories)) { var to = Path.Combine(user, "localization_override", f.Substring(words.Length + 1)); Directory.CreateDirectory(Path.GetDirectoryName(to)); File.Copy(f, to); }
            return root;
        }

        /// <summary>Waits for the engine to end. draw: a graphics card is needed, so the window opens on a desktop of its own that is never shown.</summary>
        public static Task Run(string game, string words, bool draw, string driver, ICollection<string> mods, string log, CancellationToken stop) => Task.Run(() =>
        {
            var root = Private(mods); IntPtr desk = IntPtr.Zero, job = IntPtr.Zero, env = IntPtr.Zero; var p = new Info();
            try
            {
                var si = new Startup { cb = Marshal.SizeOf(typeof(Startup)) };
                if (draw)
                {
                    var name = "STS2LauncherQuiet" + Guid.NewGuid().ToString("N").Substring(0, 8); desk = CreateDesktop(name, null, IntPtr.Zero, 0, 0x01FF, IntPtr.Zero);
                    if (desk == IntPtr.Zero) throw new Oops("Windows не дала прочитати анімації у фоні (код " + Marshal.GetLastWin32Error() + ")."); si.lpDesktop = "winsta0\\" + name;
                }
                job = CreateJobObject(IntPtr.Zero, null); var limit = new Limits { flags = 0x2000 }; if (!SetInformationJobObject(job, 9, ref limit, Marshal.SizeOf(typeof(Limits)))) Files.Log("job limit " + Marshal.GetLastWin32Error());
                var vars = Environment.GetEnvironmentVariables().Cast<DictionaryEntry>().ToDictionary(x => (string)x.Key, x => (string)x.Value, StringComparer.OrdinalIgnoreCase);
                vars["APPDATA"] = root; vars.Remove("SteamAppId"); vars.Remove("SteamGameId");
                env = Marshal.StringToHGlobalUni(string.Concat(vars.OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase).Select(x => x.Key + "=" + x.Value + "\0")) + "\0");
                var how = draw ? "--windowed --resolution 640x360 --audio-driver Dummy" + (string.IsNullOrEmpty(driver) ? "" : " --rendering-driver " + driver) : "--headless";
                var line = new StringBuilder($"\"{Path.Combine(game, "SlayTheSpire2.exe")}\" {how} --force-steam=off -- {words}");
                // below normal priority, no console, own environment; suspended until it belongs to the job
                if (!CreateProcess(null, line, IntPtr.Zero, IntPtr.Zero, false, 0x4000 | 0x08000000 | 0x400 | 0x4, env, game, ref si, out p)) throw new Oops("Не вдалося прочитати гру (код " + Marshal.GetLastWin32Error() + ").");
                if (!AssignProcessToJobObject(job, p.process)) Files.Log("job " + Marshal.GetLastWin32Error()); ResumeThread(p.thread);
                var end = DateTime.UtcNow.AddMinutes(5);
                while (WaitForSingleObject(p.process, 200) != 0)
                    if (stop.IsCancellationRequested || DateTime.UtcNow > end) { TerminateProcess(p.process, 1); WaitForSingleObject(p.process, 10000); stop.ThrowIfCancellationRequested(); throw new Oops("Гра не віддала даних за п'ять хвилин."); }
            }
            finally
            {
                foreach (var h in new[] { p.thread, p.process, job }) if (h != IntPtr.Zero) CloseHandle(h);
                if (desk != IntPtr.Zero) CloseDesktop(desk); if (env != IntPtr.Zero) Marshal.FreeHGlobal(env);
                try { var l = Path.Combine(root, "SlayTheSpire2", "logs", "godot.log"); if (File.Exists(l)) File.Copy(l, Path.Combine(Files.Data, log), true); } catch (Exception e) { Files.Log("reading log: " + e.Message); }
                for (int i = 0; i < 15 && Directory.Exists(root); i++) try { Directory.Delete(root, true); } catch { Thread.Sleep(200); }
            }
        });

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct Startup { public int cb; public string lpReserved, lpDesktop, lpTitle; public int x, y, w, h, cw, ch, fill, flags; public short show, reserved2; public IntPtr reserved3, input, output, error; }
        [StructLayout(LayoutKind.Sequential)] struct Info { public IntPtr process, thread; public int pid, tid; }
        [StructLayout(LayoutKind.Sequential)]
        struct Limits { public long processTime, jobTime; public uint flags; public UIntPtr minSet, maxSet; public uint active; public UIntPtr affinity; public uint priority, scheduling; public ulong io1, io2, io3, io4, io5, io6; public UIntPtr m1, m2, m3, m4; }
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateDesktop(string name, string device, IntPtr mode, int flags, uint access, IntPtr security);
        [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool CreateProcess(string app, StringBuilder line, IntPtr a, IntPtr b, bool inherit, uint flags, IntPtr env, string dir, ref Startup s, out Info p);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateJobObject(IntPtr a, string name);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool SetInformationJobObject(IntPtr job, int kind, ref Limits l, int size);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool AssignProcessToJobObject(IntPtr job, IntPtr p);
        [DllImport("kernel32.dll")] static extern uint ResumeThread(IntPtr t);
        [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h, uint ms);
        [DllImport("kernel32.dll")] static extern bool TerminateProcess(IntPtr p, uint code);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    }
}
