using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Sts2Launcher
{
    public partial class MainWindow : Window
    {
        static readonly string[][] Options =
        {
            new[] { "characters", "Усіх персонажів", "Герої гри доступні одразу, без проходження" },
            new[] { "modes", "Усі режими", "Щоденний, власний та інші режими в меню" },
            new[] { "ascensions", "Усі піднесення", "До 10 рівня для кожного героя, і в кооперативі теж" },
            new[] { "content", "Усі карти, реліквії та зілля", "Усе, що відкривається з часом, трапляється вже зараз" },
            new[] { "compendium", "Увесь компендіум", "Показує всі карти, реліквії та зілля без «невідомо»" },
            new[] { "skiplogo", "Пропускати заставку", "Гра відкриває меню швидше" },
        };
        static readonly string[][] DriverList = { new[] { "", "Як у грі" }, new[] { "vulkan", "Vulkan" }, new[] { "d3d12", "DirectX 12" }, new[] { "opengl3", "OpenGL" } };
        readonly Launcher L = new Launcher(); readonly string[] _args; bool _busy; string _note = ""; DateTime _checked;
        readonly System.Windows.Threading.DispatcherTimer _timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        static readonly TimeSpan Every = TimeSpan.FromMinutes(30);

        public MainWindow(string[] args, bool updated)
        {
            _args = args; _updated = updated; InitializeComponent(); L.MoveOldUnlock();
            foreach (var o in Options)
            {
                var c = new CheckBox { Margin = new Thickness(0, 5, 0, 7), IsChecked = L.Set.Options.Contains(o[0]), Tag = o[0], Content = Stack(Line(o[1], 14.5), Small(o[2])) };
                AutomationProperties.SetName(c, o[1]);
                c.Click += (s, e) => { L.Set.Options.Remove(o[0]); if (c.IsChecked == true) L.Set.Options.Add(o[0]); L.Save(); Summary(); };
                OptionList.Children.Add(c);
            }
            foreach (var d in DriverList)
            {
                var r = new RadioButton { Content = d[1], GroupName = "driver", IsChecked = L.Set.Driver == d[0], Foreground = (Brush)FindResource("Text"), Margin = new Thickness(0, 0, 18, 0) };
                r.Checked += (s, e) => { L.Set.Driver = d[0]; L.Save(); }; Drivers.Children.Add(r);
            }
            UpdateBox.IsChecked = L.Set.Update;
            RoutedEventHandler auto = async (s, e) => { L.Set.Update = UpdateBox.IsChecked == true; L.Save(); if (L.Set.Update && L.Pending().Count > 0) await Refresh(true); }; UpdateBox.Checked += auto; UpdateBox.Unchecked += auto;
            _timer.Tick += async (s, e) => { if (Idle && (DateTime.Now - _checked > Every || L.Set.Update && !Launcher.Running() && _waiting && L.Pending().Count > 0)) { await Refresh(true); await LookSelf(); } };
            Loaded += async (s, e) => { if (_args.Length == 0 && await SelfAtStart()) return; await Refresh(true); if (_updated) Say("Лаунчер оновлено до версії " + SelfUpdate.Current + ". " + _note, 0); _timer.Start(); if (_args.Length > 0) await Script(); };
            Activated += (s, e) => { if (!_busy) Draw(); };
        }
        static TextBlock Line(string t, double size) => new TextBlock { Text = t, FontSize = size };
        TextBlock Small(string t) => new TextBlock { Text = t, Style = (Style)FindResource("Small") };
        static StackPanel Stack(params UIElement[] all) { var p = new StackPanel(); foreach (var a in all) p.Children.Add(a); return p; }

        readonly bool _updated; Release _self;
        /// <summary>Before anything else: a newer launcher installs itself and starts again. True when this one is closing.</summary>
        async Task<bool> SelfAtStart()
        {
            Say("Перевіряю версію лаунчера…", -1); Lock(false); var look = LookSelf(); await Task.WhenAny(look, Task.Delay(6000)); Lock(true); Say("", 0);
            return _self != null && L.Set.UpdateSelf && !_updated && await InstallSelf(true);
        }
        /// <summary>While the window is in use the launcher only offers the button and does not restart by itself.</summary>
        async Task LookSelf()
        {
            _self = await SelfUpdate.Look(L.Home); SelfButton.Visibility = _self == null ? Visibility.Collapsed : Visibility.Visible; if (_self != null) SelfButton.Content = "Оновити лаунчер до " + _self.version;
        }
        async Task<bool> InstallSelf(bool quiet)
        {
            if (_busy || _self == null) return false; bool done = false; var r = _self;
            await Work(async () => { Say("Оновлюю лаунчер до " + r.version + "…", -1); await SelfUpdate.Install(L.Home, r, Say); done = true; }, "Перезапускаю лаунчер…", quiet);
            if (!done) return false;
            _timer.Stop(); SelfUpdate.Restart(); Application.Current.Shutdown(); return true;
        }
        async void UpdateSelfNow(object s, RoutedEventArgs e) { TakeSettings(); await InstallSelf(false); }

        bool _waiting; // an update was found while the game was running
        bool Idle => !_busy && SettingsPage.Visibility != Visibility.Visible && OwnedWindows.Count == 0;
        /// <summary>Reads the authors' lists again and, if the tick is on, installs the updates. A quiet one shows no message box.</summary>
        async Task Refresh(bool quiet = false) => await Work(async () =>
        {
            Say("Перевіряю оновлення персонажів…", -1); await L.Load(); _checked = DateTime.Now; _note = ""; _waiting = false;
            var news = L.Pending(); var here = L.Installed();
            var rest = L.Heroes.Where(h => !news.Contains(h) && L.HasUpdate(h, here.FirstOrDefault(m => m.Id == h.id))).ToList(); // unticked, or made for a newer game
            string later = rest.Count == 0 ? "" : "Не оновлюються самі: " + string.Join(", ", rest.Select(h => h.name + (L.Fits(h) ? " (без галочки)" : " (потрібна новіша гра)"))) + ".";
            if (news.Count == 0)
            {
                if (later != "") _note = later;
                else if (L.Shelves.Any(x => x.Problem != "" && x.Heroes.Count > 0)) _note = "Не вдалося перевірити всі оновлення";
                else if (here.Any(m => L.Heroes.Any(h => h.id == m.Id))) _note = "Усі встановлені персонажі мають найновішу версію";
            }
            else if (!L.Set.Update) _note = "Є оновлення: " + string.Join(", ", news.Select(h => h.name + " " + h.version));
            else if (Launcher.Running()) { _waiting = true; _note = "Є оновлення: " + string.Join(", ", news.Select(h => h.name)) + ". Встановлю, коли гру буде закрито."; }
            else _note = await L.UpdateAll(Say);
        }, null, quiet);
        /// <summary>The button under a character: look for a newer version of this one and install it, whatever the tick says.</summary>
        async Task CheckOne(Hero h) => await Work(async () =>
        {
            Say("Перевіряю: " + h.name + "…", -1); await L.Load(); _checked = DateTime.Now;
            var shelf = L.Shelves.FirstOrDefault(x => x.Repo == h.From); var now = shelf?.Heroes.FirstOrDefault(x => x.id == h.id);
            if (shelf == null || shelf.Problem != "" || now == null) throw new Oops(shelf != null && shelf.Problem != "" ? shelf.Problem : $"Персонажа «{h.name}» більше немає в репозиторії автора.");
            var m = L.Installed().FirstOrDefault(x => x.Id == h.id);
            if (!L.HasUpdate(now, m)) { _note = $"{now.name}: найновіша версія {m?.Version}"; return; }
            await L.Install(now, Say); _note = $"Оновлено: {now.name} {now.version}";
        }, null);
        async Task Work(Func<Task> what, string done, bool quiet = false)
        {
            if (_busy) return; _busy = true; Lock(false);
            try { await what(); Say(done ?? _note, 0); }
            catch (Exception e)
            {
                Files.Log("ERROR " + e); Say(e is Oops ? e.Message : "Не вдалося: " + e.Message, 0);
                if (_args.Length == 0 && !quiet) MessageBox.Show(this, e is Oops ? e.Message : "Не вдалося виконати дію: " + e.Message + "\n\nПодробиці в LauncherData\\launcher.log.", "Лаунчер");
            }
            finally { _busy = false; Lock(true); Draw(); }
        }
        void Lock(bool on) { PlayButton.IsEnabled = CleanButton.IsEnabled = SelfButton.IsEnabled = ReloadButton.IsEnabled = MainPage.IsEnabled = SettingsPage.IsEnabled = on; }
        void Say(string text, double part)
        {
            Dispatcher.Invoke(() => { Status.Text = text; Bar.Visibility = part == 0 ? Visibility.Hidden : Visibility.Visible; Bar.IsIndeterminate = part < 0; Bar.Value = Math.Max(0, part); });
        }

        void Draw()
        {
            var here = L.Installed(); var ver = L.GameVersion();
            GameLine.Text = Launcher.IsGame(L.Set.Game) ? $"Версія {ver} · {L.Set.Game}" : "Гру не знайдено. Вкажи її теку в налаштуваннях.";
            CheckedLine.Text = _checked == default(DateTime) ? "" : $"Перевірено о {_checked:HH:mm}. Лаунчер перевіряє оновлення під час запуску й щопівгодини.";
            Authors.Children.Clear(); Others.Children.Clear();
            foreach (var shelf in L.Shelves)
            {
                var head = new DockPanel { Margin = new Thickness(0, 0, 0, 8), LastChildFill = false };
                head.Children.Add(new TextBlock { Text = "Автор: " + shelf.Author, Style = (Style)FindResource("H"), Margin = new Thickness(0) });
                if (shelf.Link != "") { var go = Small2("Сторінка на GitHub", () => Process.Start(shelf.Link)); go.Margin = new Thickness(12, 0, 0, 0); head.Children.Add(go); }
                Authors.Children.Add(head);
                if (shelf.Problem != "") Authors.Children.Add(new Border { Background = (Brush)FindResource("Panel"), CornerRadius = new CornerRadius(6), Padding = new Thickness(12, 9, 12, 9), Margin = new Thickness(0, 0, 0, 14), Child = Small(shelf.Problem) });
                var cards = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) }; Authors.Children.Add(cards);
                foreach (var h in shelf.Heroes) cards.Children.Add(Card(h, here.FirstOrDefault(m => m.Id == h.id), ver));
            }
            if (L.Shelves.Count == 0 && !_busy) Authors.Children.Add(Small("Не вказано жодного репозиторію. Додай його в налаштуваннях."));
            foreach (var m in here.Where(m => m.Id != Launcher.OptionsMod && L.Heroes.All(h => h.id != m.Id && L.Former(h)?.Id != m.Id)))
            {
                var c = new CheckBox { Content = Stack(Line(m.Name + "  " + m.Version, 14.5)), IsChecked = L.Wanted(m.Id, m.On), Margin = new Thickness(0, 4, 0, 4) }; AutomationProperties.SetName(c, m.Name);
                c.Click += (s, e) => { L.Set.Mods[m.Id] = c.IsChecked == true; L.Save(); Summary(); }; Others.Children.Add(c);
                if (m.Id == Launcher.OldUnlock) ((StackPanel)c.Content).Children.Add(Small("Замінено галочкою «Усіх персонажів»"));
            }
            OthersBox.Visibility = Others.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed; Summary();
        }
        void Summary()
        {
            var here = L.Installed(); int heroes = L.Heroes.Count(h => { var m = here.FirstOrDefault(x => x.Id == h.id); return L.Mine(h) && L.Ticked(h, m); });
            PlayNote.Text = $"персонажів: {heroes}, галочок: {L.Set.Options.Count}";
        }
        UIElement Card(Hero h, InstalledMod m, string game)
        {
            var rival = L.Rival(h); if (rival != null) m = null; // the same mod id is already taken by another author
            bool on = rival == null && L.Ticked(h, m), update = L.HasUpdate(h, m);
            var pic = new Border { Height = 172, CornerRadius = new CornerRadius(8, 8, 0, 0), Background = (Brush)FindResource("Line") };
            try
            {
                if (h.image != "" && File.Exists(L.ImageFile(h)))
                {
                    var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.DecodePixelWidth = 640; b.UriSource = new Uri(L.ImageFile(h)); b.EndInit();
                    pic.Background = new ImageBrush(b) { Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Top };
                }
            }
            catch (Exception e) { Files.Log("picture: " + e.Message); }
            var state = m == null ? $"Не встановлено · {Math.Max(1, h.size / 1048576)} МБ" : update ? $"Встановлено {m.Version}, є {h.version}" : $"Встановлено {m.Version}";
            var tick = new CheckBox { IsChecked = on, Content = Stack(new TextBlock { Text = h.name, FontSize = 19, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, -3, 0, 0) }) }; AutomationProperties.SetName(tick, h.name);
            var body = Stack(tick, new TextBlock { Text = h.description, Margin = new Thickness(0, 8, 0, 8) }, Small(state)); body.Margin = new Thickness(14, 12, 14, 14);
            if (update) { var line = (TextBlock)body.Children[2]; line.Foreground = (Brush)FindResource("Gold"); }
            if (game != "" && !string.IsNullOrEmpty(h.min_game_version) && Files.Compare(game, h.min_game_version) < 0) body.Children.Add(new TextBlock { Text = $"Потрібна гра {h.min_game_version} або новіша", Foreground = (Brush)FindResource("Gold"), FontSize = 12.5 });
            if (rival != null) { body.Children.Add(new TextBlock { Text = $"Мод із таким самим ідентифікатором ({h.id}) вже є в автора {rival.Author}. Разом вони не працюють.", Foreground = (Brush)FindResource("Gold"), FontSize = 12.5 }); tick.IsEnabled = false; }
            var row = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            if (rival == null && m == null) row.Children.Add(Small2("Завантажити", async () => await Work(async () => { await L.Install(h, Say); L.Set.Mods[h.id] = true; L.Save(); }, "Готово: " + h.name)));
            if (rival == null && m != null) { var up = Small2(update ? "Оновити до " + h.version : "Перевірити оновлення", async () => await CheckOne(h)); if (update) up.Background = (Brush)FindResource("Red"); row.Children.Add(up); }
            if (m != null) row.Children.Add(Small2("Видалити файли", async () =>
            {
                if (MessageBox.Show(this, $"Видалити файли персонажа «{h.name}» з гри?\n\nВерсію {m.Version} буде стерто. З репозиторію можна завантажити {h.version}. Збереження лишаться.", "Лаунчер", MessageBoxButton.OKCancel) == MessageBoxResult.OK)
                    await Work(() => { L.Remove(h); L.Set.Mods[h.id] = false; L.Save(); return Task.CompletedTask; }, "Файли видалено: " + h.name);
            }));
            body.Children.Add(row);
            var card = new Border { Width = 320, Margin = new Thickness(0, 0, 14, 14), CornerRadius = new CornerRadius(8), Background = (Brush)FindResource("Panel"), BorderThickness = new Thickness(2), BorderBrush = (Brush)FindResource(on ? "Red" : "Line"), Child = Stack(pic, body) };
            tick.Click += (s, e) => { L.Set.Mods[h.id] = tick.IsChecked == true; L.Save(); card.BorderBrush = (Brush)FindResource(tick.IsChecked == true ? "Red" : "Line"); Summary(); };
            return card;
        }
        Button Small2(string text, Action act) { var b = new Button { Content = text, FontSize = 13, Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(0, 0, 8, 0) }; b.Click += (s, e) => act(); return b; }

        // ---------- buttons ----------
        async void PlayModded(object s, RoutedEventArgs e)
        {
            TakeSettings(); var risk = L.RunsAtRisk();
            if (risk.Count > 0 && MessageBox.Show(this, "Є незавершений забіг за вимкненого персонажа: " + string.Join(", ", risk) + ".\nБез нього цей забіг не вдасться продовжити.\n\nУсе одно запустити?", "Лаунчер", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            await Work(async () => { await Prepare(); L.Start(false); }, "Запускаю гру з модами через Steam"); After();
        }
        async Task Prepare() { if (L.Set.Backup) { Say("Копіюю збереження…", -1); await Task.Run(() => L.Backup()); } await L.Apply(Say); }
        async void PlayClean(object s, RoutedEventArgs e)
        {
            TakeSettings(); await Work(async () => { if (L.Set.Backup) { Say("Копіюю збереження…", -1); await Task.Run(() => L.Backup()); } L.Start(true); }, "Запускаю чисту гру через Steam"); After();
        }
        void After() { if (L.Set.CloseAfter && Status.Text.StartsWith("Запускаю")) Close(); }
        async void Reload(object s, RoutedEventArgs e) { TakeSettings(); await Refresh(); await LookSelf(); }
        async void ShowSettings(object s, RoutedEventArgs e)
        {
            bool open = SettingsPage.Visibility != Visibility.Visible;
            if (open) { SelfBox.IsChecked = L.Set.UpdateSelf; SelfLine.Text = "Версія лаунчера " + SelfUpdate.Current; GameBox.Text = L.Set.Game; RepoBox.Text = string.Join("\r\n", L.Set.Repos); CloseBox.IsChecked = L.Set.CloseAfter; BackupBox.IsChecked = L.Set.Backup; }
            bool other = false; if (!open) other = TakeSettings();
            SettingsPage.Visibility = open ? Visibility.Visible : Visibility.Collapsed; MainPage.Visibility = open ? Visibility.Collapsed : Visibility.Visible; SettingsButton.Content = open ? "Готово" : "Налаштування";
            if (other) await Refresh(); else Draw();
        }
        bool TakeSettings()
        {
            if (SettingsPage.Visibility != Visibility.Visible) return false;
            var repos = RepoBox.Text.Split('\r', '\n').Select(r => r.Trim().TrimEnd('/')).Where(r => r != "").Distinct().ToList(); bool other = !repos.SequenceEqual(L.Set.Repos); L.Set.Repos = repos; L.Set.Game = GameBox.Text.Trim(); L.Set.CloseAfter = CloseBox.IsChecked == true; L.Set.UpdateSelf = SelfBox.IsChecked == true; L.Set.Backup = BackupBox.IsChecked == true; L.Save(); return other;
        }
        void PickGame(object s, RoutedEventArgs e)
        {
            var d = new Microsoft.Win32.OpenFileDialog { Filter = "SlayTheSpire2.exe|SlayTheSpire2.exe", Title = "Вибери SlayTheSpire2.exe" }; if (d.ShowDialog(this) == true) GameBox.Text = Path.GetDirectoryName(d.FileName);
        }
        static void Open(string dir) { if (Directory.Exists(dir)) Process.Start("explorer.exe", "\"" + dir + "\""); else MessageBox.Show("Теки ще немає: " + dir, "Лаунчер"); }
        void OpenMods(object s, RoutedEventArgs e) => Open(L.Mods);
        void OpenLogs(object s, RoutedEventArgs e) => Open(Path.Combine(L.UserData, "logs"));
        void OpenBackups(object s, RoutedEventArgs e) => Open(L.Backups);
        async void BackupNow(object s, RoutedEventArgs e) => await Work(async () => { Say("Копіюю збереження…", -1); if (await Task.Run(() => L.Backup()) == null) throw new Oops("Збережень гри на цьому комп'ютері не знайдено."); }, "Копію збережень зроблено");
        async void RestoreFrom(object s, RoutedEventArgs e)
        {
            var d = new Microsoft.Win32.OpenFileDialog { Filter = "Копії збережень|*.zip", InitialDirectory = L.Backups, Title = "Вибери копію збережень" }; if (d.ShowDialog(this) != true) return;
            if (MessageBox.Show(this, "Замінити поточні збереження копією " + Path.GetFileNameWithoutExtension(d.FileName) + "?\n\nСпершу буде зроблено копію поточних. Якщо Steam Cloud запропонує вибір, залиш файли з цього комп'ютера.", "Лаунчер", MessageBoxButton.OKCancel, MessageBoxImage.Warning) != MessageBoxResult.OK) return;
            await Work(() => Task.Run(() => L.Restore(d.FileName)), "Збереження відновлено");
        }
        void ShowPublish(object s, RoutedEventArgs e) { TakeSettings(); new PublishWindow(L) { Owner = this }.ShowDialog(); }

        // --apply: do everything "Play" does except starting the game; --start-mods, --start-clean: start it; --shot <png> [settings|publish]: picture of the window
        async Task Script()
        {
            int i;
            if (_args.Contains("--apply")) await Work(Prepare, "applied");
            if ((i = Array.IndexOf(_args, "--shot")) >= 0)
            {
                FrameworkElement w = this; if (_args.Contains("settings")) ShowSettings(null, null); PublishWindow p = null; if (_args.Contains("publish")) { p = new PublishWindow(L); p.Show(); w = p; }
                await Task.Delay(500); var c = (FrameworkElement)((Window)w).Content; var r = new RenderTargetBitmap((int)w.ActualWidth, (int)w.ActualHeight, 96, 96, PixelFormats.Pbgra32); var v = new DrawingVisual();
                using (var d = v.RenderOpen()) { d.DrawRectangle(Background, null, new Rect(0, 0, w.ActualWidth, w.ActualHeight)); d.DrawRectangle(new VisualBrush(c) { Stretch = Stretch.None }, null, new Rect(c.Margin.Left, c.Margin.Top, c.ActualWidth, c.ActualHeight)); }
                r.Render(v); var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(r)); using (var f = File.Create(_args[i + 1])) png.Save(f);
            }
            if (_args.Contains("--start-clean")) L.Start(true); if (_args.Contains("--start-mods")) L.Start(false);
            Files.Log("script: " + Status.Text); if (!_args.Contains("--stay")) Application.Current.Shutdown(Status.Text == "applied" || !_args.Contains("--apply") ? 0 : 1);
        }
    }
}
