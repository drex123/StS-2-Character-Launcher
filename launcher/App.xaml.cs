using System;
using System.Linq;
using System.Threading;
using System.Windows;

namespace Sts2Launcher
{
    public partial class App : Application
    {
        static Mutex _one;
        async void ReadGallery(string repo, string id)
        {
            int code = 0; ShutdownMode = ShutdownMode.OnExplicitShutdown; try { await Gallery.Publish(new Launcher(), repo, id, (t, p) => { }); Files.Log("gallery " + id); } catch (Exception x) { Files.Log("gallery: " + x); code = 1; }
            Shutdown(code);
        }
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            DispatcherUnhandledException += (s, x) => { Files.Log("ERROR " + x.Exception); MessageBox.Show(x.Exception is Oops ? x.Exception.Message : "Сталася помилка: " + x.Exception.Message + "\n\nПодробиці в LauncherData\\launcher.log.", "Лаунчер"); x.Handled = true; };
            // Command line, for scripts: --pack <mod folder> <picture> <repository folder> [description] [name] [--push]
            if (e.Args.Length >= 4 && e.Args[0] == "--pack")
            {
                int code = 0; var a = e.Args.Where(x => x != "--push").ToArray();
                try { var h = Publish.Add(a[1], a[2], a.ElementAtOrDefault(5) ?? "", a.ElementAtOrDefault(4) ?? "", a[3]); if (e.Args.Contains("--push")) Publish.Push(a[3], h.name + " " + h.version); Files.Log("packed " + e.Args[1]); }
                catch (Exception x) { Files.Log("pack: " + x); code = 1; }
                Shutdown(code); return;
            }
            // --gallery <repository folder> <mod id>: read cards and animations from the installed mod (the game runs for about a minute)
            if (e.Args.Length == 3 && e.Args[0] == "--gallery") { ReadGallery(e.Args[1], e.Args[2]); return; }
            if (e.Args.Length == 2 && e.Args[0] == "--release")
            {
                int code = 0; try { SelfUpdate.Publish(e.Args[1]); } catch (Exception x) { Files.Log("release: " + x); code = 1; }
                Shutdown(code); return;
            }
            // --updated: started by the previous version, which is just closing
            bool updated = e.Args.Length == 1 && e.Args[0] == "--updated"; var args = updated ? new string[0] : e.Args;
            bool first; _one = new Mutex(true, "STS2-Launcher", out first);
            if (!first && updated) try { first = _one.WaitOne(10000); } catch (AbandonedMutexException) { first = true; }
            if (!first && args.Length == 0) { MessageBox.Show("Лаунчер уже відкрито.", "Лаунчер"); Shutdown(); return; }
            SelfUpdate.Clean(); new MainWindow(args, updated).Show();
        }
    }
}
