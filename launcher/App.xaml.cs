using System;
using System.Linq;
using System.Threading;
using System.Windows;

namespace Sts2Launcher
{
    public partial class App : Application
    {
        static Mutex _one;
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            DispatcherUnhandledException += (s, x) => { Files.Log("ERROR " + x.Exception); MessageBox.Show(x.Exception is Oops ? x.Exception.Message : "Сталася помилка: " + x.Exception.Message + "\n\nПодробиці в LauncherData\\launcher.log.", "Лаунчер"); x.Handled = true; };
            // Command line, for scripts: --pack <mod folder> <picture> <repository folder> [description] [name] [--push]
            if (e.Args.Length >= 4 && e.Args[0] == "--pack")
            {
                int code = 0; var a = e.Args.Where(x => x != "--push").ToArray();
                try { var h = Publish.Add(a[1], a[2], a.ElementAtOrDefault(5) ?? "", a.ElementAtOrDefault(4) ?? "", a[3]); if (e.Args.Contains("--push")) Publish.Push(a[3], h.name + " " + h.version, ""); Files.Log("packed " + e.Args[1]); }
                catch (Exception x) { Files.Log("pack: " + x); code = 1; }
                Shutdown(code); return;
            }
            bool first; _one = new Mutex(true, "STS2-Launcher", out first);
            if (!first && e.Args.Length == 0) { MessageBox.Show("Лаунчер уже відкрито.", "Лаунчер"); Shutdown(); return; }
            new MainWindow(e.Args).Show();
        }
    }
}
