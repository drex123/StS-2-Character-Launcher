using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using Path = System.IO.Path;

namespace Sts2Launcher
{
    public partial class MainWindow : Window
    {
        static readonly string[][] Options =
        {
            new[] { "characters", "Усіх персонажів", "Герої гри доступні одразу, без проходження" },
            new[] { "modes", "Усі режими", "Щоденний, власний та інші режими в меню" },
            new[] { "ascensions", "Усі піднесення", "До 10 рівня для кожного героя, і в мережевій грі теж" },
            new[] { "content", "Усі карти, реліквії та зілля", "Усе, що відкривається з часом, трапляється вже зараз" },
            new[] { "compendium", "Увесь компендіум", "Показує всі карти, реліквії та зілля без «невідомо»" },
            new[] { "skiplogo", "Пропускати заставку", "Гра відкриває меню швидше" },
        };
        static readonly string[][] UaWays =
        {
            new[] { Ukrainian.Mod, "Мод", "Для запуску з модами" },
            new[] { Ukrainian.Replace, "Заміна", "Для запуску з модами й без них" },
        };
        async Task TurnUkrainian(string way, bool on) => await Work(() => L.Ukr.Turn(way, on, Say), "Український переклад: " + (way == Ukrainian.Mod ? "мод" : "заміну") + (on ? " увімкнено" : " вимкнено"));
        void DrawUkrainian()
        {
            foreach (CheckBox c in UaList.Children) c.IsChecked = L.Ukr.Has((string)c.Tag);
            bool enabled = L.Ukr.CanPickFont;
            FontPicker.IsEnabled = enabled;
            FontPicker.Opacity = enabled ? 1 : 0.45;
            FontPicker.ToolTip = enabled ? null : "Увімкни «Мод» або «Заміну», щоб вибрати шрифт.";
            var selected = L.Ukr.Font;
            foreach (RadioButton r in FontList.Children) r.IsChecked = (string)r.Tag == selected;
            UaLine.Text = L.Ukr.State(); UaLine.Visibility = UaLine.Text == "" ? Visibility.Collapsed : Visibility.Visible;
        }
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
                Root.Margin = maximized ? new Thickness(SystemParameters.WindowResizeBorderThickness.Left + 3) : new Thickness(0);
                MaximizeButton.Content = maximized ? "\uE923" : "\uE922";
                MaximizeButton.ToolTip = maximized ? "Відновити" : "Розгорнути";
                AutomationProperties.SetName(MaximizeButton, (string)MaximizeButton.ToolTip);
            };
            L.MoveOldUnlock();
            foreach (var o in Options)
            {
                var c = new CheckBox { Margin = new Thickness(0, 6, 0, 10), IsChecked = L.Set.Options.Contains(o[0]), Tag = o[0], Content = Stack(Line(o[1], 14.5), Small(o[2])) };
                AutomationProperties.SetName(c, o[1]);
                c.Turned(() => { L.Set.Options.Remove(o[0]); if (c.IsChecked == true) L.Set.Options.Add(o[0]); L.Save(); Summary(); });
                var row = new Border { Background = (Brush)FindResource("Panel"), CornerRadius = new CornerRadius(12), Margin = new Thickness(0, 0, 0, 8), Padding = new Thickness(18, 13, 18, 13), Child = c }; c.Margin = new Thickness(0); OptionList.Children.Add(row);
            }
            foreach (var o in UaWays)
            {
                var c = new CheckBox { Tag = o[0], Margin = new Thickness(0, 0, 16, 0), VerticalAlignment = VerticalAlignment.Center, Content = Line(o[1], 14), ToolTip = o[2] }; AutomationProperties.SetName(c, "Український переклад: " + o[1]);
                c.Click += async (s, e) => await TurnUkrainian(o[0], c.IsChecked == true); UaList.Children.Add(c);
            }
            foreach (var f in new[] { new[] { "vatra2", "Vatra Slab v2", "Основний. Збільшені проміжки між літерами" }, new[] { "vatra", "Vatra Slab", "Проміжки між буквами, як в оригінальній грі" }, new[] { "vatra3", "Vatra Slab v3", "Проміжки як на картах у лаунчері" } })
            {
                var r = new RadioButton { Tag = f[0], GroupName = "font", Padding = new Thickness(8, 6, 8, 6), Margin = new Thickness(0, 0, 6, 0), Content = f[1], ToolTip = "Шрифт у грі з модами. " + f[2] }; AutomationProperties.SetName(r, "Шрифт: " + f[1]);
                r.Click += async (s, e) => await Work(() => L.Ukr.PickFont(f[0], Say), "Шрифт " + f[1] + " буде з наступного запуску гри"); FontList.Children.Add(r);
            }
            foreach (var d in DriverList)
            {
                var r = new RadioButton { Content = d[1], GroupName = "driver", IsChecked = L.Set.Driver == d[0], Margin = new Thickness(0, 0, 8, 0) };
                r.Checked += (s, e) => { L.Set.Driver = d[0]; L.Save(); }; Drivers.Children.Add(r);
            }
            UpdateBox.IsChecked = L.Set.Update;
            RoutedEventHandler auto = async (s, e) => { L.Set.Update = UpdateBox.IsChecked == true; L.Save(); if (L.Set.Update && L.Pending().Count > 0) await Refresh(true); }; UpdateBox.Checked += auto; UpdateBox.Unchecked += auto;
            _timer.Tick += async (s, e) => { if (Idle && (DateTime.Now - _checked > Every || L.Set.Update && !Launcher.Running() && _waiting && L.Pending().Count > 0)) { await Refresh(true); await LookSelf(); } };
            Loaded += async (s, e) => { Gallery.Sweep(L); if (_args.Length == 0 && await SelfAtStart()) return; await Refresh(true); if (_updated) Say("Лаунчер оновлено до версії " + SelfUpdate.Current + ". " + _note, 0); _timer.Start(); if (_args.Length > 0) await Script(); };
            Activated += (s, e) => { if (!_busy) Draw(); };
            foreach (var v in new[] { CatalogScroll, OptionsPage, SettingsPage }) Anim.Glide(v);
            foreach (var b in new[] { HeroesButton, OptionsButton, SettingsButton }) b.Foreground = (Brush)FindResource("Dim"); HeroesButton.Foreground = (Brush)FindResource("Text"); Navigation.SizeChanged += (s, e) => MoveMark(0);
            PreviewKeyDown += Keys; GuardModal(); Lights();
            TopRow.SizeChanged += (s, e) => Search.Width = e.NewSize.Width < 1000 ? 190 : 280; // room for the translation in a small window
        }

        // ---------- moving parts of the window ----------
        Button _page; void MoveMark(int ms) { var b = _page ?? HeroesButton; var at = b.TransformToAncestor((Visual)Mark.Parent).Transform(new Point(0, 0)); Mark.To(WidthProperty, Math.Max(1, b.ActualWidth - 24), Math.Max(1, ms)); ((TranslateTransform)Mark.RenderTransform).To(TranslateTransform.XProperty, at.X + 12, Math.Max(1, ms)); }
        /// <summary>Two slow lights behind everything. They take the colour of the open character.</summary>
        readonly List<GradientStop> _lights = new List<GradientStop>();
        void Lights()
        {
            foreach (var p in new[] { new[] { -.12, -.35, .75, 26 }, new[] { .5, .35, .8, 34 } })
            {
                var a = new GradientStop(Color.FromArgb(70, 150, 28, 62), 0); _lights.Add(a); var e = new Ellipse { Fill = new RadialGradientBrush { GradientStops = { a, new GradientStop(Color.FromArgb(0, 20, 12, 24), 1) } } }; var t = new TranslateTransform(); e.RenderTransform = t; Sky.Children.Add(e);
                Sky.SizeChanged += (s, x) => { double w = x.NewSize.Width; e.Width = w * p[2]; e.Height = w * p[2] * .8; Canvas.SetLeft(e, w * p[0]); Canvas.SetTop(e, x.NewSize.Height * p[1]); }; if (!Anim.On) continue;
                foreach (var d in new[] { TranslateTransform.XProperty, TranslateTransform.YProperty }) { var m = new DoubleAnimation(-70, 90, TimeSpan.FromSeconds(d == TranslateTransform.XProperty ? p[3] : p[3] * .7)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } }; Timeline.SetDesiredFrameRate(m, 20); t.BeginAnimation(d, m); }
            }
        }
        void Light(Color c) { foreach (var l in _lights) l.BeginAnimation(GradientStop.ColorProperty, new ColorAnimation(Color.FromArgb(70, (byte)(c.R * .66), (byte)(c.G * .66), (byte)(c.B * .66)), TimeSpan.FromMilliseconds(700))); }

        // ---------- windows inside the window ----------
        // The shade catches everything until the last moment of the closing: neither the release of the click that closed the window nor a second hurried click may reach what lies beneath.
        Func<Key, bool> _keys; Action _closed; IInputElement _before; bool _closing, _outside; int _shutAt; Border _shade; Grid _hold;
        bool ModalOpen => Modal.Visibility == Visibility.Visible && Modal.Children.Count > 0;
        bool Empty(object at) => at == _shade || at is ScrollViewer; // a scroll viewer answers for the empty places beside its text
        void GuardModal()
        {
            Modal.PreviewMouseLeftButtonDown += (s, e) => _outside = !_closing && Empty(e.OriginalSource);
            Modal.MouseLeftButtonUp += (s, e) => { if (_outside && Empty(e.OriginalSource)) CloseModal(); _outside = false; e.Handled = true; };
            PreviewMouseLeftButtonDown += (s, e) => { if (e.ClickCount > 1 && !ModalOpen && Environment.TickCount - _shutAt < 1000) e.Handled = true; }; // the second half of a double click
        }
        public void ShowModal(UIElement content, Func<Key, bool> keys = null, Action closed = null)
        {
            if (ModalOpen && !_closing) { var c = _closed; _closed = null; c?.Invoke(); } else _before = Keyboard.FocusedElement;
            _closing = _outside = false; _keys = keys; _closed = closed; Modal.Children.Clear(); var shade = _shade = new Border { Background = new SolidColorBrush(Color.FromArgb(222, 9, 7, 12)) }; System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(shade, true);
            var hold = _hold = new Grid { Focusable = true, FocusVisualStyle = null, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Children = { content } }; System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(hold, true); KeyboardNavigation.SetTabNavigation(hold, KeyboardNavigationMode.Cycle); KeyboardNavigation.SetControlTabNavigation(hold, KeyboardNavigationMode.Cycle); KeyboardNavigation.SetDirectionalNavigation(hold, KeyboardNavigationMode.Contained);
            Modal.Children.Add(shade); Modal.Children.Add(hold); Modal.Visibility = Visibility.Visible; Modal.To(OpacityProperty, 1, 180, 0); hold.Focus();
        }
        public void CloseModal()
        {
            if (!ModalOpen || _closing) return; var c = _closed; _closed = null; _keys = null; _closing = true; _shutAt = Environment.TickCount; _hold.IsHitTestVisible = false; var gone = _shade;
            Modal.To(OpacityProperty, 0, 150, null, 0, () => { if (_closing && _shade == gone) { _closing = false; Modal.Children.Clear(); Modal.Visibility = Visibility.Collapsed; } }); _before?.Focus(); c?.Invoke();
        }
        void Keys(object sender, KeyEventArgs e)
        {
            if (ModalOpen)
            {
                if (_closing) e.Handled = true; else if (e.Key == Key.Escape) { CloseModal(); e.Handled = true; } else if (_keys != null && _keys(e.Key)) e.Handled = true;
                else if (!_hold.IsKeyboardFocusWithin) { _hold.Focus(); e.Handled = true; }
            }
            else if (e.Key == Key.Escape && _hero != null && !(e.OriginalSource is TextBox t && t.Text != "")) { CloseHero(); e.Handled = true; }
        }
        
        /// <summary>A question in the launcher's own look. False when it was closed. Without a second button it only informs.</summary>
        public Task<bool> Ask(string title, string text, string yes, string no = "Скасувати")
        {
            var done = new TaskCompletionSource<bool>(); bool answer = false; var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 22, 0, 0) };
            if (no != null) { var n = new Button { Content = no, Margin = new Thickness(0, 0, 8, 0) }; n.Click += (s, e) => CloseModal(); buttons.Children.Add(n); }
            var y = new Button { Content = yes, Style = (Style)FindResource("Primary") }; y.Click += (s, e) => { answer = true; CloseModal(); }; buttons.Children.Add(y);
            var box = new Border { Width = 470, Background = (Brush)FindResource("Panel"), BorderBrush = (Brush)FindResource("Line"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(16), Padding = new Thickness(26, 22, 26, 22), Child = Stack(new TextBlock { Text = title, Style = (Style)FindResource("H") }, new TextBlock { Text = text, FontSize = 14.5, LineHeight = 22, Foreground = (Brush)FindResource("Dim") }, buttons) };
            ShowModal(box, null, () => done.TrySetResult(answer)); box.Rise(0, 18, 260); y.Focus(); return done.Task;
        }

        // ---------- a character's page ----------
        HeroPage _hero;
        public void OpenHero(Hero h)
        {
            _hero = new HeroPage(this, L, h); HeroHost.Children.Clear(); HeroHost.Children.Add(_hero); MainPage.Visibility = Visibility.Collapsed; HeroHost.Visibility = Visibility.Visible; HeroHost.Rise(0, 26, 340);
        }
        public void CloseHero()
        {
            if (_hero == null) return; CloseModal(); _hero = null; HeroHost.Children.Clear(); HeroHost.Visibility = Visibility.Collapsed; MainPage.Visibility = Visibility.Visible; Light(Color.FromRgb(226, 59, 94)); Draw(); MainPage.Rise(0, -14, 260);
        }
        public void Tint(Color c) => Light(c);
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
            if (!IsInitialized) return; ApplySearch();
            CatalogScroll?.ScrollToTop();
        }

        void ApplySearch()
        {
            if (Authors == null || EmptySearch == null) return;
            string query = Search.Text.Trim();
            bool found = false;
            foreach (StackPanel group in Authors.Children.OfType<StackPanel>())
            {
                var cards = group.Children.OfType<FlowPanel>().Single(); bool author = Matches((string)group.Tag, query); var fit = cards.Children.Cast<FrameworkElement>().Where(c => author || Matches((string)c.Tag, query)).ToList();
                cards.Show(fit); group.Visibility = fit.Count > 0 || query.Length == 0 ? Visibility.Visible : Visibility.Collapsed; found |= fit.Count > 0;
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
        bool Idle => !_busy && ReadingHero == "" && SettingsPage.Visibility != Visibility.Visible && Modal.Visibility != Visibility.Visible && OwnedWindows.Count == 0;
        /// <summary>Reads the authors' lists again and, if the tick is on, installs the updates. A quiet one shows no message box.</summary>
        async Task Refresh(bool quiet = false) => await Work(async () =>
        {
            Say("Перевіряю оновлення персонажів…", -1); await Task.WhenAll(L.Load(), L.Ukr.Look()); _checked = DateTime.Now; _note = ""; _waiting = false;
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
            if ((L.Set.Update || L.Ukr.Broken) && !Launcher.Running()) try { if (await L.Ukr.Update(Say)) _note = ("Оновлено український переклад. " + _note).Trim(); } catch (Exception e) { Files.Log("translation: " + e); }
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
        public async Task<bool> Work(Func<Task> what, string done, bool quiet = false)
        {
            if (_busy || quiet && Gallery.Reading) return false; _busy = true; Lock(false); string wrong = null;
            try { if (Gallery.Reading) { Say("Зупиняю зчитування карток…", -1); await Gallery.Stop(); } await what(); Say(done ?? _note, 0); }
            catch (Exception e)
            {
                Files.Log("ERROR " + e); Say(e is Oops ? e.Message : "Не вдалося: " + e.Message, 0);
                wrong = e is Oops ? e.Message : "Не вдалося виконати дію: " + e.Message + "\n\nПодробиці в LauncherData\\launcher.log.";
            }
            finally { _busy = false; Lock(true); Draw(); }
            if (wrong != null && _args.Length == 0 && !quiet) await Ask("Не вийшло", wrong, "Зрозуміло", null); return wrong == null;
        }
        public string ReadingHero { get; private set; } = "";
        /// <summary>Reads the cards out of sight; the window stays free. Any work with the mods ends the reading first.</summary>
        public async Task ReadCards(Hero h)
        {
            if (ReadingHero != "" || _busy) return; ReadingHero = h.id; string wrong = null; Action<string, double> say = (t, p) => { if (!_busy) Say(h.name + ": " + t.Substring(0, 1).ToLower() + t.Substring(1), p); };
            var work = Gallery.ReadHere(L, h, say); _hero?.Again(h.id);
            try { await work; if (!_busy) Say("Картки зчитано: " + h.name, 0); }
            catch (Exception e) { Files.Log("read " + e); wrong = e is Oops ? e.Message : "Не вдалося зчитати картки: " + e.Message; if (!_busy) Say(wrong, 0); }
            ReadingHero = ""; _hero?.Again(h.id); if (wrong != null && !_busy && _args.Length == 0) await Ask("Картки не зчитано", wrong, "Зрозуміло", null);
        }
        void Lock(bool on) { PlayButton.IsEnabled = CleanButton.IsEnabled = Navigation.IsEnabled = OptionsPage.IsEnabled = ReloadButton.IsEnabled = HeroHost.IsEnabled = MainPage.IsEnabled = SettingsPage.IsEnabled = on; }
        public void Say(string text, double part)
        {
            Dispatcher.Invoke(() => { Status.Text = text; Status.Visibility = text == "" ? Visibility.Collapsed : Visibility.Visible; Bar.Visibility = part == 0 ? Visibility.Collapsed : Visibility.Visible; Bar.IsIndeterminate = part < 0; Bar.Value = Math.Max(0, part); });
        }

        void Draw()
        {
            var here = L.Installed(); var ver = L.GameVersion();
            GameLine.ToolTip = L.Set.Game;
            GameLine.Text = Launcher.IsGame(L.Set.Game) ? $"Версія гри {ver}" : "Гру не знайдено. Вкажи її теку в налаштуваннях.";
            CheckedLine.Text = _checked == default(DateTime) ? "" : $"Перевірено о {_checked:HH:mm}";
            Authors.Children.Clear(); Others.Children.Clear(); if (_hero != null) { var now = L.Heroes.FirstOrDefault(x => x.id == _hero.H.id && x.From == _hero.H.From); _hero.Head(now ?? _hero.H); }

            foreach (var shelf in L.Shelves)
            {
                var group = new StackPanel { Tag = shelf.Author, Margin = new Thickness(0, 0, 0, 26) }; Authors.Children.Add(group);
                var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) }; group.Children.Add(head);
                head.Children.Add(new TextBlock { Text = shelf.Author, Style = (Style)FindResource("H"), Margin = new Thickness(0), VerticalAlignment = VerticalAlignment.Center });
                if (shelf.Link != "") { var go = Small2("GitHub ↗", () => Process.Start(shelf.Link)); go.Style = (Style)FindResource("Quiet"); go.Foreground = (Brush)FindResource("Dim"); go.Margin = new Thickness(6, 2, 0, 0); head.Children.Add(go); }
                if (shelf.Problem != "") { var t = Small(shelf.Problem); t.Margin = new Thickness(0, 0, 0, 12); group.Children.Add(t); }
                bool wide = shelf.Heroes.Count == 1; var cards = wide ? new FlowPanel { ItemW = 860, ItemH = 226, Gap = 20, Stretch = true } : new FlowPanel { ItemW = 330, ItemH = 388, Gap = 20, Stretch = true }; group.Children.Add(cards);
                foreach (var h in shelf.Heroes) cards.Children.Add(Tile(h, wide));
            }
            ApplySearch();
            if (L.Shelves.Count == 0 && !_busy) Authors.Children.Add(Small("Не вказано жодного репозиторію. Додай його в налаштуваннях."));
            foreach (var m in here.Where(m => m.Id != Launcher.OptionsMod && !Ukrainian.Own(m.Id) && L.Heroes.All(h => h.id != m.Id && L.Former(h)?.Id != m.Id)))
            {
                var c = new CheckBox { Content = Stack(Line(m.Name + "  " + m.Version, 14.5)), IsChecked = L.Wanted(m.Id, m.On), Margin = new Thickness(0, 4, 0, 4) }; AutomationProperties.SetName(c, m.Name);
                c.Turned(() => { L.Set.Mods[m.Id] = c.IsChecked == true; L.Save(); Summary(); }); Others.Children.Add(c);
                if (m.Id == Launcher.OldUnlock) ((StackPanel)c.Content).Children.Add(Small("Замінено галочкою «Усіх персонажів»"));
            }
            OthersBox.Visibility = Others.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed; Summary(); DrawUkrainian();
        }
        void Summary()
        {
            var here = L.Installed(); int heroes = L.Heroes.Count(h => { var m = here.FirstOrDefault(x => x.Id == h.id); return L.Mine(h) && L.Ticked(h, m); });
            PlayNote.Text = $"{Words.Many(heroes, "персонаж", "персонажі", "персонажів")}\n{Words.Many(L.Set.Options.Count, "параметр", "параметри", "параметрів")}";
        }
        readonly Dictionary<string, BitmapSource> _pictures = new Dictionary<string, BitmapSource>();
        public BitmapSource HeroPicture(Hero h)
        {
            var f = L.ImageFile(h); BitmapSource b; if (h.image == "" || !File.Exists(f)) return null; if (_pictures.TryGetValue(f, out b)) return b;
            try { b = Gallery.Read(f, 900); } catch (Exception e) { Files.Log("picture: " + e.Message); } return _pictures[f] = b;
        }
        InstalledMod Here(Hero h) => L.Rival(h) != null ? null : L.Installed().FirstOrDefault(m => m.Id == h.id);
        /// <summary>One line: what is installed and what is newer.</summary>
        public TextBlock State(Hero h)
        {
            var m = Here(h); bool up = L.HasUpdate(h, m); var rival = L.Rival(h); var t = Small(m == null ? $"Не встановлено · {Math.Max(1, h.size / 1048576)} МБ" : up ? $"Встановлено {m.Version}, є {h.version}" : $"Встановлено {m.Version}");
            if (up) t.Foreground = (Brush)FindResource("Gold");
            if (rival != null) t.Text = $"Мод із таким самим ідентифікатором ({h.id}) вже є в автора {rival.Author}. Разом вони не працюють."; else if (!L.Fits(h)) t.Text += $" · потрібна гра {h.min_game_version} або новіша"; if (rival != null || !L.Fits(h)) t.Foreground = (Brush)FindResource("Gold"); return t;
        }
        CheckBox Switch(Hero h, string label)
        {
            var c = new CheckBox { IsChecked = L.Rival(h) == null && L.Ticked(h, Here(h)), IsEnabled = L.Rival(h) == null, Content = label, ToolTip = "Чи буде персонаж у грі з модами", VerticalAlignment = VerticalAlignment.Center }; AutomationProperties.SetName(c, h.name + ": у грі"); c.Turned(() => { L.Set.Mods[h.id] = c.IsChecked == true; L.Save(); Summary(); }); return c;
        }
        /// <summary>The buttons of a character: the same under its picture and on its page.</summary>
        public Panel Actions(Hero h, bool page)
        {
            var row = new WrapPanel(); var m = Here(h); bool rival = L.Rival(h) != null, update = L.HasUpdate(h, m); Action<Button> add = b => { b.Margin = new Thickness(0, 0, 8, 0); row.Children.Add(b); };
            if (page) { var c = Switch(h, "У грі"); c.Margin = new Thickness(0, 0, 20, 0); row.Children.Add(c); }
            if (!rival && m == null) add(Small2("Завантажити", async () => await Work(async () => { await L.Install(h, Say); L.Set.Mods[h.id] = true; L.Save(); }, "Готово: " + h.name)));
            if (!rival && m != null) { var b = Small2(update ? "Оновити до " + h.version : "Перевірити оновлення", async () => await CheckOne(h)); if (update) b.Style = (Style)FindResource("Primary"); add(b); }
            if (page && m != null) add(Small2("Видалити файли", async () =>
            {
                if (await Ask($"Видалити файли персонажа «{h.name}»?", $"Версію {m.Version} буде стерто з гри. З репозиторію можна завантажити {h.version}. Збереження лишаться.", "Видалити")) await Work(() => { L.Remove(h); L.Set.Mods[h.id] = false; L.Save(); return Task.CompletedTask; }, "Файли видалено: " + h.name);
            }));
            return row;
        }
        FrameworkElement Tile(Hero h, bool wide)
        {
            var source = HeroPicture(h); var pic = new Border { Background = source == null ? (Brush)FindResource("Raised") : new ImageBrush(source) { Stretch = Stretch.UniformToFill } }; if (source == null) pic.Child = new TextBlock { Text = h.name.Substring(0, 1), FontSize = 72, FontWeight = FontWeights.Bold, Foreground = (Brush)FindResource("Dim"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var frame = new Grid { ClipToBounds = true, Children = { pic, new Border { Background = new LinearGradientBrush(Color.FromArgb(0, 23, 20, 30), Color.FromRgb(23, 20, 30), wide ? 0 : 90) { StartPoint = wide ? new Point(.6, 0) : new Point(0, .55), EndPoint = wide ? new Point(1, 0) : new Point(0, 1) }, Margin = new Thickness(0, 0, -1, -1), IsHitTestVisible = false } } };
            var open = new Button { Style = (Style)FindResource("Quiet"), Padding = new Thickness(0), Content = frame, HorizontalContentAlignment = HorizontalAlignment.Stretch, Height = wide ? 226 : 206, ToolTip = "Картки, реліквії та анімації" }; AutomationProperties.SetName(open, h.name + ": відкрити сторінку"); open.Click += (s, e) => OpenHero(h); pic.Height = open.Height;
            var about = new TextBlock { Text = h.description, Style = (Style)FindResource("Small"), Height = 38, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 6, 0, 12), ToolTip = h.description }; var sw = Switch(h, null); DockPanel.SetDock(sw, Dock.Right); sw.Margin = new Thickness(8, 0, -12, 0);
            var acts = Actions(h, false); var more = Small2("Картки й опис", () => OpenHero(h)); more.Margin = new Thickness(0, 0, 8, 0); acts.Children.Insert(0, more);
            var body = Stack(new DockPanel { Children = { sw, new TextBlock { Text = h.name, FontFamily = (FontFamily)FindResource("Big"), FontSize = 22, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis } } }, State(h), about, acts); body.Margin = wide ? new Thickness(20, 0, 26, 0) : new Thickness(18, 10, 18, 0); if (wide) { body.VerticalAlignment = VerticalAlignment.Center; open.Width = 390; DockPanel.SetDock(open, Dock.Left); }
            var card = new Border { Background = (Brush)FindResource("Panel"), CornerRadius = new CornerRadius(16), Child = wide ? new DockPanel { Children = { open, body } } : (Panel)Stack(open, body), Tag = h.name }; card.SizeChanged += (s, e) => card.Clip = new RectangleGeometry(new Rect(e.NewSize), 16, 16); open.Grow(pic, 1.05); return new Grid { Tag = h.name, Children = { card } };
        }
        Button Small2(string text, Action act) { var b = new Button { Content = text, FontSize = 13, Padding = new Thickness(12, 7, 12, 7) }; b.Click += (s, e) => act(); return b; }

        // ---------- buttons ----------
        async void PlayModded(object s, RoutedEventArgs e)
        {
            TakeSettings(); var risk = L.RunsAtRisk();
            if (risk.Count > 0 && !await Ask("Є незавершений забіг", "Він за вимкненого персонажа: " + string.Join(", ", risk) + ". Без нього цей забіг не вдасться продовжити.", "Усе одно запустити")) return;
            await LaunchGame(false);
        }
        async void PlayClean(object s, RoutedEventArgs e)
        {
            TakeSettings();
            await LaunchGame(true);
        }

        void ShowLoading(bool visible)
        {
            LauncherSurface.IsEnabled = !visible;
            LauncherSurface.Effect = visible ? new System.Windows.Media.Effects.BlurEffect { Radius = 12 } : null;
            LoadingLayer.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            LoadingRotation.BeginAnimation(RotateTransform.AngleProperty, visible
                ? new DoubleAnimation(0, 360, TimeSpan.FromMilliseconds(900)) { RepeatBehavior = RepeatBehavior.Forever }
                : null);
        }

        async Task Prepare(bool clean)
        {
            if (L.Set.Backup) { Say("Копіюю збереження…", -1); await Task.Run(() => L.Backup()); }
            if (!clean) await L.Apply(Say);
        }

        async Task LaunchGame(bool clean)
        {
            bool started = await Work(async () =>
            {
                ShowLoading(true);
                try
                {
                    await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
                    await Prepare(clean);
                    if (!IsLoaded) return;
                    var log = Path.Combine(L.UserData, "logs", "godot.log");
                    var previous = File.GetLastWriteTimeUtc(log);
                    L.Start(clean);
                    await WaitForMenu(log, previous);
                }
                finally { ShowLoading(false); }
            }, "Гру запущено");
            if (started && IsLoaded && L.Set.CloseAfter) Close();
        }

        async Task WaitForMenu(string log, DateTime previous)
        {
            var clock = Stopwatch.StartNew();
            bool seen = false;
            while (IsLoaded && clock.Elapsed.TotalSeconds < 120)
            {
                await Task.Delay(400);
                if (!Launcher.Running())
                {
                    if (seen) throw new Oops("Гра закрилася під час завантаження.");
                    if (clock.Elapsed.TotalSeconds > 60) throw new Oops("Гра не запустилася. Перевір Steam і спробуй ще раз.");
                    continue;
                }
                seen = true;
                if (await Task.Run(() => MenuLoaded(log, previous))) return;
            }
        }

        static bool MenuLoaded(string log, DateTime previous)
        {
            try
            {
                if (File.GetLastWriteTimeUtc(log) == previous) return false;
                using (var file = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var reader = new StreamReader(file))
                {
                    string line;
                    while ((line = reader.ReadLine()) != null)
                        if (line.Contains("[Startup] Time to main menu") || line.Contains("main menu loaded (complete)")) return true;
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return false;
        }
        async void Reload(object s, RoutedEventArgs e) { TakeSettings(); await Refresh(); await LookSelf(); }
        async void Navigate(object sender, RoutedEventArgs e)
        {
            bool changingRepo = SettingsPage.Visibility == Visibility.Visible && TakeSettings();
            var page = (Button)sender; var order = new List<Button> { HeroesButton, OptionsButton, SettingsButton }; int was = order.IndexOf(_page ?? HeroesButton), now = order.IndexOf(page); _page = page; MoveMark(260);
            foreach (var button in order) button.Foreground = (Brush)FindResource(button == page ? "Text" : "Dim");
            if (_hero != null) { _hero = null; HeroHost.Children.Clear(); HeroHost.Visibility = Visibility.Collapsed; Light(Color.FromRgb(226, 59, 94)); }
            if (now != was) (page == HeroesButton ? MainPage : page == OptionsButton ? OptionsPage : (UIElement)SettingsPage).SlideIn(now > was ? 50 : -50);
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
            base.OnClosing(e); if (!e.Cancel) Gallery.Abandon();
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
        async void Open(string dir) { if (Directory.Exists(dir)) Process.Start("explorer.exe", "\"" + dir + "\""); else await Ask("Теки ще немає", dir, "Зрозуміло", null); }
        void OpenMods(object s, RoutedEventArgs e) => Open(L.Mods);
        void OpenLogs(object s, RoutedEventArgs e) => Open(Path.Combine(L.UserData, "logs"));
        void OpenBackups(object s, RoutedEventArgs e) => Open(L.Backups);
        async void BackupNow(object s, RoutedEventArgs e) => await Work(async () => { Say("Копіюю збереження…", -1); if (await Task.Run(() => L.Backup()) == null) throw new Oops("Збережень гри на цьому комп'ютері не знайдено."); }, "Копію збережень зроблено");
        async void RestoreFrom(object s, RoutedEventArgs e)
        {
            var d = new Microsoft.Win32.OpenFileDialog { Filter = "Копії збережень|*.zip", InitialDirectory = L.Backups, Title = "Вибери копію збережень" }; if (d.ShowDialog(this) != true) return;
            if (!await Ask("Замінити поточні збереження?", "Їх замінить копія " + Path.GetFileNameWithoutExtension(d.FileName) + ". Спершу буде зроблено копію поточних. Якщо Steam Cloud запропонує вибір, залиш файли з цього комп'ютера.", "Замінити")) return;
            await Work(() => Task.Run(() => L.Restore(d.FileName)), "Збереження відновлено");
        }
        void ShowPublish(object s, RoutedEventArgs e) { TakeSettings(); new PublishWindow(L) { Owner = this }.ShowDialog(); }

        // --ukrainian mod|replace|both|off: pick the translation; --font vatra|vatra2|vatra3; --apply: do everything "Play" does except starting the game; --start-mods, --start-clean: start it; --shot <png> [settings|publish]: picture of the window
        async Task Script()
        {
            int i;
            if ((i = Array.IndexOf(_args, "--ukrainian")) >= 0) foreach (var w in new[] { Ukrainian.Mod, Ukrainian.Replace }) { bool on = _args[i + 1] == w || _args[i + 1] == "both"; if (L.Ukr.Has(w) != on) await TurnUkrainian(w, on); }
            if ((i = Array.IndexOf(_args, "--font")) >= 0) { await Work(() => L.Ukr.PickFont(_args[i + 1], Say), "font"); DrawUkrainian(); }
            if (_args.Contains("--apply")) await Work(() => Prepare(false), "applied");
            if ((i = Array.IndexOf(_args, "--shot")) >= 0)
            {
                FrameworkElement w = this; if (_args.Contains("small")) { Width = MinWidth; Height = MinHeight; } if (_args.Contains("wide")) { Width = 1900; Height = 1000; } await Task.Delay(100); if (_args.Contains("settings")) Navigate(SettingsButton, null); PublishWindow p = null; if (_args.Contains("options")) Navigate(OptionsButton, null); if (_args.Contains("ask")) _ = Ask("Видалити файли персонажа «Северин»?", "Версію 0.7.0 буде стерто з гри. Збереження лишаться.", "Видалити");
                    int at = Array.IndexOf(_args, "hero"); if (at > 0) { OpenHero(L.Heroes.First(x => x.id == _args[at + 1])); await _hero.Script(_args); } if (_args.Contains("publish")) { p = new PublishWindow(L); p.Show(); w = p; }
                if (_args.Contains("loading")) ShowLoading(true);
                await Task.Delay(900); var c = (FrameworkElement)((Window)w).Content; var r = new RenderTargetBitmap((int)w.ActualWidth, (int)w.ActualHeight, 96, 96, PixelFormats.Pbgra32); var v = new DrawingVisual();
                using (var d = v.RenderOpen()) { d.DrawRectangle(Background, null, new Rect(0, 0, w.ActualWidth, w.ActualHeight)); d.DrawRectangle(new VisualBrush(c) { Stretch = Stretch.None }, null, new Rect(c.Margin.Left, c.Margin.Top, c.ActualWidth, c.ActualHeight)); }
                r.Render(v); var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(r)); using (var f = File.Create(_args[i + 1])) png.Save(f);
            }
            if (_args.Contains("--start-clean")) L.Start(true); if (_args.Contains("--start-mods")) L.Start(false);
            Files.Log("script: " + Status.Text); if (!_args.Contains("--stay")) Application.Current.Shutdown(Status.Text == "applied" || !_args.Contains("--apply") ? 0 : 1);
        }
    }
}
