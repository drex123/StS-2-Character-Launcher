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
using System.Windows.Media.Animation;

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
            _args = args; _updated = updated; InitializeComponent();
            StateChanged += (sender, args) =>
            {
                bool maximized = WindowState == WindowState.Maximized;
                MaximizeButton.Content = maximized ? "\uE923" : "\uE922";
                MaximizeButton.ToolTip = maximized ? "Відновити" : "Розгорнути";
                AutomationProperties.SetName(MaximizeButton, (string)MaximizeButton.ToolTip);
            };
            L.MoveOldUnlock();
            foreach (var o in Options)
            {
                var c = new CheckBox { Margin = new Thickness(0, 6, 0, 10), IsChecked = L.Set.Options.Contains(o[0]), Tag = o[0], Content = Stack(Line(o[1], 14.5), Small(o[2])) };
                AutomationProperties.SetName(c, o[1]);
                c.Click += (s, e) => { L.Set.Options.Remove(o[0]); if (c.IsChecked == true) L.Set.Options.Add(o[0]); L.Save(); Summary(); };
                OptionList.Children.Add(new Border
                {
                    Background = (Brush)FindResource("Panel"), CornerRadius = new CornerRadius(8),
                    Margin = new Thickness(0, 0, 0, 9), Padding = new Thickness(18, 9, 18, 9), Child = c
                });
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
        void CloseWindow(object sender, RoutedEventArgs e) => Close();
        void MinimizeWindow(object sender, RoutedEventArgs e) => SystemCommands.MinimizeWindow(this);
        void MaximizeWindow(object sender, RoutedEventArgs e)
        {
            if (WindowState == WindowState.Maximized) SystemCommands.RestoreWindow(this);
            else SystemCommands.MaximizeWindow(this);
        }

        void SearchKey(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == System.Windows.Input.Key.Escape) Search.Clear();
        }

        static bool Matches(string value, string query) =>
            value.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0;

        void Filter(object sender, TextChangedEventArgs e)
        {
            ApplySearch();
            CatalogScroll?.ScrollToTop();
        }

        void ApplySearch()
        {
            if (Authors == null || EmptySearch == null) return;
            string query = Search.Text.Trim();
            bool found = false;
            foreach (StackPanel group in Authors.Children.OfType<StackPanel>())
            {
                var cards = group.Children.OfType<WrapPanel>().Single();
                bool authorMatch = Matches((string)group.Tag, query);
                bool any = false;
                foreach (Border card in cards.Children)
                {
                    bool visible = authorMatch || Matches((string)card.Tag, query);
                    card.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
                    any |= visible;
                }
                group.Visibility = any || query.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
                found |= any;
            }
            EmptySearch.Visibility = !found && query.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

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
        void Lock(bool on) { PlayButton.IsEnabled = CleanButton.IsEnabled = Navigation.IsEnabled = OptionsPage.IsEnabled = ReloadButton.IsEnabled = MainPage.IsEnabled = SettingsPage.IsEnabled = on; }
        void Say(string text, double part)
        {
            Dispatcher.Invoke(() => { Status.Text = text; Bar.Visibility = part == 0 ? Visibility.Collapsed : Visibility.Visible; Bar.IsIndeterminate = part < 0; Bar.Value = Math.Max(0, part); });
        }

        void Draw()
        {
            var here = L.Installed(); var ver = L.GameVersion();
            GameLine.ToolTip = L.Set.Game;
            GameLine.Text = Launcher.IsGame(L.Set.Game) ? $"Версія гри {ver}" : "Гру не знайдено. Вкажи її теку в налаштуваннях.";
            CheckedLine.Text = _checked == default(DateTime) ? "" : $"Перевірено о {_checked:HH:mm}";
            Authors.Children.Clear(); Others.Children.Clear();

            foreach (var shelf in L.Shelves)
            {
                var group = new StackPanel { Tag = shelf.Author };
                Authors.Children.Add(group);
                var head = new DockPanel { Margin = new Thickness(0, 0, 0, 8), LastChildFill = false };
                head.Children.Add(new TextBlock { Text = shelf.Author, Style = (Style)FindResource("H"), Margin = new Thickness(0) });
                if (shelf.Link != "") { var go = Small2("GitHub ↗", () => Process.Start(shelf.Link)); go.Margin = new Thickness(12, 0, 0, 0); head.Children.Add(go); }
                group.Children.Add(head);
                if (shelf.Problem != "") group.Children.Add(new Border { Background = (Brush)FindResource("Panel"), CornerRadius = new CornerRadius(6), Padding = new Thickness(12, 9, 12, 9), Margin = new Thickness(0, 0, 0, 14), Child = Small(shelf.Problem) });
                var cards = new WrapPanel { Margin = new Thickness(0, 4, 0, 6) };
                cards.SizeChanged += (sender, args) =>
                {
                    if (!args.WidthChanged || args.NewSize.Width <= 0) return;
                    int columns = Math.Max(1, (int)(args.NewSize.Width / 238));
                    cards.ItemWidth = Math.Floor(args.NewSize.Width / columns);
                };
                group.Children.Add(cards);
                foreach (var h in shelf.Heroes) cards.Children.Add(Card(h, here.FirstOrDefault(m => m.Id == h.id), ver));
            }
            ApplySearch();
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
            PlayNote.Text = $"Персонажів: {heroes} · Параметрів: {L.Set.Options.Count}";
        }
        void ShowDescription(Hero hero)
        {
            var close = new Button
            {
                Content = "Закрити", IsCancel = true, HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 18, 0, 0)
            };
            var description = new ScrollViewer
            {
                MaxHeight = 330, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Content = Line(hero.description, 15)
            };
            var dialog = new Window
            {
                Owner = this, WindowStartupLocation = WindowStartupLocation.CenterOwner,
                WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize,
                ShowInTaskbar = false, SizeToContent = SizeToContent.Height, Width = 460,
                Title = hero.name, Background = (Brush)FindResource("Panel"),
                Content = new Border
                {
                    BorderThickness = new Thickness(1), BorderBrush = (Brush)FindResource("Gold"),
                    Padding = new Thickness(22), Child = Stack(
                        new TextBlock { Text = hero.name, Style = (Style)FindResource("H") },
                        description, close)
                }
            };
            dialog.ShowDialog();
        }

        static Brush PortraitGradient(BitmapSource source)
        {
            var pixels = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
            var sample = new byte[4];
            double red = 0, green = 0, blue = 0, weight = 0;
            for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                int px = (2 * x + 1) * pixels.PixelWidth / 32;
                int py = (2 * y + 1) * pixels.PixelHeight / 32;
                pixels.CopyPixels(new Int32Rect(px, py, 1, 1), sample, 4, 0);
                int max = Math.Max(sample[0], Math.Max(sample[1], sample[2]));
                int min = Math.Min(sample[0], Math.Min(sample[1], sample[2]));
                double w = sample[3] * (20 + max - min);
                red += sample[2] * w;
                green += sample[1] * w;
                blue += sample[0] * w;
                weight += w;
            }
            if (weight == 0) return Brushes.Transparent;
            byte Channel(double value) => (byte)Math.Min(255, value / weight * 1.5 + 20);
            var color = Color.FromRgb(Channel(red), Channel(green), Channel(blue));
            var gradient = new RadialGradientBrush
            {
                Center = new Point(0.5, 0.28), GradientOrigin = new Point(0.5, 0.28),
                RadiusX = 0.94, RadiusY = 0.86
            };
            gradient.GradientStops.Add(new GradientStop(color, 0));
            gradient.GradientStops.Add(new GradientStop(Color.FromArgb(215, color.R, color.G, color.B), 0.42));
            gradient.GradientStops.Add(new GradientStop(Color.FromArgb(0, color.R, color.G, color.B), 1));
            gradient.Freeze();
            return gradient;
        }

        static void FadeGlow(Border glow, double opacity)
        {
            var animation = new DoubleAnimation(opacity, TimeSpan.FromMilliseconds(350))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            };
            glow.BeginAnimation(OpacityProperty, animation);
        }

        UIElement Card(Hero h, InstalledMod m, string game)
        {
            var rival = L.Rival(h); if (rival != null) m = null; // the same mod id is already taken by another author
            bool on = rival == null && L.Ticked(h, m), update = L.HasUpdate(h, m);
            var pic = new Border
            {
                Height = 144, Margin = new Thickness(15, 16, 15, 0),
                CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1),
                BorderBrush = (Brush)FindResource("Line"), Background = (Brush)FindResource("Panel")
            };
            var glow = new Border { Opacity = 0, IsHitTestVisible = false, Margin = new Thickness(5) };
            try
            {
                if (h.image != "" && File.Exists(L.ImageFile(h)))
                {
                    var b = new BitmapImage();
                    b.BeginInit();
                    b.CacheOption = BitmapCacheOption.OnLoad;
                    b.DecodePixelWidth = 480;
                    b.UriSource = new Uri(L.ImageFile(h));
                    b.EndInit();
                    pic.Background = new ImageBrush(b) { Stretch = Stretch.UniformToFill };
                    glow.Background = PortraitGradient(b);
                    pic.MouseEnter += (sender, args) => FadeGlow(glow, 1);
                    pic.MouseLeave += (sender, args) => FadeGlow(glow, 0);
                }
                else
                {
                    pic.Child = new TextBlock
                    {
                        Text = h.name.Substring(0, 1), FontFamily = new FontFamily("Georgia"),
                        FontSize = 52, HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    };
                }
            }
            catch (Exception e) { Files.Log("picture: " + e.Message); }
            var state = m == null ? $"Не встановлено · {Math.Max(1, h.size / 1048576)} МБ" : update ? $"Встановлено {m.Version}, є {h.version}" : $"Встановлено {m.Version}";
            var tick = new CheckBox { IsChecked = on, Content = Stack(new TextBlock { Text = h.name, FontFamily = new FontFamily("Georgia"), FontSize = 20, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, -3, 0, 0) }) }; AutomationProperties.SetName(tick, h.name);
            var status = Small(state);
            status.Margin = new Thickness(0, 6, 0, 0);
            if (update) status.Foreground = (Brush)FindResource("Gold");
            var body = Stack(tick, status);
            body.Margin = new Thickness(16, 10, 16, 12);
            if (game != "" && !string.IsNullOrEmpty(h.min_game_version) && Files.Compare(game, h.min_game_version) < 0) body.Children.Add(new TextBlock { Text = $"Потрібна гра {h.min_game_version} або новіша", Foreground = (Brush)FindResource("Gold"), FontSize = 12.5 });
            if (rival != null) { body.Children.Add(new TextBlock { Text = $"Мод із таким самим ідентифікатором ({h.id}) вже є в автора {rival.Author}. Разом вони не працюють.", Foreground = (Brush)FindResource("Gold"), FontSize = 12.5 }); tick.IsEnabled = false; }
            var row = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            if (!string.IsNullOrWhiteSpace(h.description))
            {
                var info = Small2("Опис", () => ShowDescription(h));
                info.ToolTip = h.description;
                row.Children.Add(info);
            }
            if (rival == null && m == null) row.Children.Add(Small2("Завантажити", async () => await Work(async () => { await L.Install(h, Say); L.Set.Mods[h.id] = true; L.Save(); }, "Готово: " + h.name)));
            if (rival == null && m != null) { var up = Small2(update ? "Оновити до " + h.version : "Перевірити оновлення", async () => await CheckOne(h)); if (update) up.Background = (Brush)FindResource("Red"); row.Children.Add(up); }
            if (m != null) row.Children.Add(Small2("Видалити файли", async () =>
            {
                if (MessageBox.Show(this, $"Видалити файли персонажа «{h.name}» з гри?\n\nВерсію {m.Version} буде стерто. З репозиторію можна завантажити {h.version}. Збереження лишаться.", "Лаунчер", MessageBoxButton.OKCancel) == MessageBoxResult.OK)
                    await Work(() => { L.Remove(h); L.Set.Mods[h.id] = false; L.Save(); return Task.CompletedTask; }, "Файли видалено: " + h.name);
            }));
            body.Children.Add(row);
            var content = new Grid { Background = (Brush)FindResource("Frame") };
            content.Children.Add(glow);
            content.Children.Add(Stack(pic, body));
            var card = new Border
            {
                Tag = h.name, Margin = new Thickness(0, 0, 14, 14),
                BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(6),
                BorderBrush = on ? (Brush)FindResource("Gold") : Brushes.Transparent, Child = content
            };
            pic.ToolTip = h.description;
            pic.Cursor = tick.IsEnabled ? System.Windows.Input.Cursors.Hand : System.Windows.Input.Cursors.Arrow;
            pic.MouseLeftButtonUp += (sender, args) =>
            {
                if (!tick.IsEnabled) return;
                tick.IsChecked = tick.IsChecked != true;
                SaveSelection();
            };
            tick.Click += (sender, args) => SaveSelection();
            void SaveSelection()
            {
                L.Set.Mods[h.id] = tick.IsChecked == true;
                L.Save();
                card.BorderBrush = tick.IsChecked == true ? (Brush)FindResource("Gold") : Brushes.Transparent;
                Summary();
            }
            return card;
        }
        Button Small2(string text, Action act) { var b = new Button { Content = text, FontSize = 13, Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(0, 0, 6, 6) }; b.Click += (s, e) => act(); return b; }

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
        async void Navigate(object sender, RoutedEventArgs e)
        {
            bool changingRepo = SettingsPage.Visibility == Visibility.Visible && TakeSettings();
            var page = (Button)sender;
            foreach (var button in new[] { HeroesButton, OptionsButton, SettingsButton })
                button.Tag = button == page ? "active" : null;
            MainPage.Visibility = page == HeroesButton ? Visibility.Visible : Visibility.Collapsed;
            OptionsPage.Visibility = page == OptionsButton ? Visibility.Visible : Visibility.Collapsed;
            SettingsPage.Visibility = page == SettingsButton ? Visibility.Visible : Visibility.Collapsed;
            if (page == SettingsButton)
            {
                SelfBox.IsChecked = L.Set.UpdateSelf;
                SelfLine.Text = "Версія лаунчера " + SelfUpdate.Current;
                GameBox.Text = L.Set.Game;
                RepoBox.Text = string.Join("\r\n", L.Set.Repos);
                CloseBox.IsChecked = L.Set.CloseAfter;
                BackupBox.IsChecked = L.Set.Backup;
            }
            if (changingRepo) await Refresh();
            else if (page == HeroesButton) Draw();
        }
        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            if (IsLoaded) TakeSettings();
            base.OnClosing(e);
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
                FrameworkElement w = this; if (_args.Contains("settings")) Navigate(SettingsButton, null); PublishWindow p = null; if (_args.Contains("options")) Navigate(OptionsButton, null); if (_args.Contains("publish")) { p = new PublishWindow(L); p.Show(); w = p; }
                await Task.Delay(500); var c = (FrameworkElement)((Window)w).Content; var r = new RenderTargetBitmap((int)w.ActualWidth, (int)w.ActualHeight, 96, 96, PixelFormats.Pbgra32); var v = new DrawingVisual();
                using (var d = v.RenderOpen()) { d.DrawRectangle(Background, null, new Rect(0, 0, w.ActualWidth, w.ActualHeight)); d.DrawRectangle(new VisualBrush(c) { Stretch = Stretch.None }, null, new Rect(c.Margin.Left, c.Margin.Top, c.ActualWidth, c.ActualHeight)); }
                r.Render(v); var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(r)); using (var f = File.Create(_args[i + 1])) png.Save(f);
            }
            if (_args.Contains("--start-clean")) L.Start(true); if (_args.Contains("--start-mods")) L.Start(false);
            Files.Log("script: " + Status.Text); if (!_args.Contains("--stay")) Application.Current.Shutdown(Status.Text == "applied" || !_args.Contains("--apply") ? 0 : 1);
        }
    }
}
