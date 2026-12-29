using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Sts2Launcher
{
    /// <summary>Everything about one character: the hero in motion, cards, relics and potions.</summary>
    public class HeroPage : Grid
    {
        readonly MainWindow _w; readonly Launcher _l; public Hero H { get; private set; }
        readonly DockPanel _head = new DockPanel { Margin = new Thickness(38, 12, 38, 12) }; readonly StackPanel _tabs = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(38, 0, 38, 12) }; readonly Grid _body = new Grid();
        Gallery _g; CardView _v; bool _gone; string _tab = "about";
        readonly Dictionary<string, FrameworkElement> _pages = new Dictionary<string, FrameworkElement>();
        static readonly string[][] Tabs = { new[] { "about", "Огляд" }, new[] { "cards", "Картки" }, new[] { "items", "Реліквії та зілля" } };

        public HeroPage(MainWindow w, Launcher l, Hero h)
        {
            _w = w; _l = l; H = h; RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); RowDefinitions.Add(new RowDefinition());
            Children.Add(_head); SetRow(_tabs, 1); Children.Add(_tabs); SetRow(_body, 2); Children.Add(_body);
            Unloaded += (s, e) => _gone = true; Head(h); _ = Open();
        }
        T R<T>(string k) => (T)_w.FindResource(k);
        TextBlock Text(string t, double size, string brush = "Text") => new TextBlock { Text = t, FontSize = size, Foreground = R<Brush>(brush) };
        TextBlock Title(string t) => new TextBlock { Text = t, Style = R<Style>("H"), FontSize = 17, Margin = new Thickness(0, 22, 0, 10) };
        ScrollViewer Scroll(UIElement c) { var v = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Content = c }; Anim.Glide(v); return v; }
        static StackPanel Stack(params UIElement[] all) { var p = new StackPanel(); foreach (var a in all) p.Children.Add(a); return p; }

        /// <summary>Name, version, switch and buttons; drawn again after every action.</summary>
        public void Head(Hero h)
        {
            H = h; _head.Children.Clear();
            var back = new Button { Content = "←", FontSize = 18, Width = 42, Height = 42, Padding = new Thickness(0), Margin = new Thickness(0, 0, 18, 0), ToolTip = "Назад (Esc)" }; AutomationProperties.SetName(back, "Назад"); back.Click += (s, e) => _w.CloseHero(); _head.Children.Add(back);
            var act = _w.Actions(h, true); act.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(act, Dock.Right); _head.Children.Add(act);
            _head.Children.Add(Stack(new TextBlock { Text = h.name, FontFamily = R<FontFamily>("Big"), FontSize = 30, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis }, _w.State(h)));
        }

        // ---------- loading ----------
        /// <summary>The reading of this character has begun or ended.</summary>
        public void Again(string id) { if (!_gone && H.id == id && _g == null) _ = Open(); }
        int _opening;
        async Task Open()
        { int turn = ++_opening; Gallery got = null;
            var bar = new ProgressBar { Width = 260, IsIndeterminate = true, Margin = new Thickness(0, 14, 0, 0) }; var wait = Stack(Text("Відкриваю картки…", 15, "Dim"), bar); wait.HorizontalAlignment = HorizontalAlignment.Center; wait.VerticalAlignment = VerticalAlignment.Center; _body.Children.Clear(); _body.Children.Add(wait); _tabs.Children.Clear(); string problem = null;
            try { got = await Gallery.Load(H, _l.Installed().FirstOrDefault(m => m.Id == H.id), (t, p) => Dispatcher.Invoke(() => { bar.IsIndeterminate = p < 0; bar.Value = Math.Max(0, p); })); }
            catch (Exception e) { Files.Log("gallery " + H.id + ": " + e); problem = e is Oops ? e.Message : "Не вдалося завантажити картки. Перевір інтернет і спробуй ще раз."; }
            if (_gone || turn != _opening) return; _g = got; if (_g == null) { Without(problem); return; }
            _v = new CardView(_g); _w.Tint(_v.Tint); foreach (var t in Tabs)
            {
                int n = t[0] == "cards" ? _g.Data.cards.Count : t[0] == "items" ? _g.Data.relics.Count + _g.Data.potions.Count : -1; if (n == 0) continue;
                var b = new RadioButton { Content = t[1] + (n > 0 ? "  " + n : ""), Tag = t[0], GroupName = "tab", FontSize = 14, Padding = new Thickness(17, 8, 17, 8) }; b.Checked += (s, e) => Turn(t[0]); _tabs.Children.Add(b);
            }
            Choose("about");
        }
        public void Choose(string tab) { foreach (RadioButton b in _tabs.Children) if ((string)b.Tag == tab) { b.IsChecked = true; b.UpdateLayout(); } }
        void Turn(string tab)
        {
            int from = Array.FindIndex(Tabs, t => t[0] == _tab), to = Array.FindIndex(Tabs, t => t[0] == tab); _tab = tab; FrameworkElement p;
            if (!_pages.TryGetValue(tab, out p)) _pages[tab] = p = tab == "cards" ? CardsPage() : tab == "items" ? ItemsPage() : AboutPage();
            _body.Children.Clear(); _body.Children.Add(p); p.SlideIn(to >= from ? 40 : -40);
        }
        /// <summary>The author has published nothing: show what the list knows and offer to read the cards from the game.</summary>
        void Without(string problem)
        {
            _body.Children.Clear(); var p = new StackPanel { MaxWidth = 620, Margin = new Thickness(38, 10, 38, 30) }; var pic = _w.HeroPicture(H);
            if (pic != null) p.Children.Add(new Border { CornerRadius = new CornerRadius(14), Height = 340, Background = new ImageBrush(pic) { Stretch = Stretch.UniformToFill } });
            p.Children.Add(new TextBlock { Text = H.description, FontSize = 16, LineHeight = 25, Margin = new Thickness(0, 20, 0, 0) });
            bool here = _l.Installed().Any(m => m.Id == H.id);
            p.Children.Add(new TextBlock { Text = problem ?? "Автор ще не виклав карток цього персонажа. " + (here ? "Лаунчер може зчитати їх зі встановленого мода. Гра при цьому не відкривається." : "Завантаж персонажа, і лаунчер зможе зчитати їх із гри."), Style = R<Style>("Small"), Margin = new Thickness(0, 18, 0, 14) });
            if (_w.ReadingHero == H.id) { ((TextBlock)p.Children[p.Children.Count - 1]).Text = "Зчитую картки й анімації у фоні. Лаунчером можна користуватися далі, картки з'являться тут самі."; p.Children.Add(new ProgressBar { IsIndeterminate = true, Height = 4, Width = 260, HorizontalAlignment = HorizontalAlignment.Left }); }
            else if (problem != null) p.Children.Add(Go("Спробувати ще раз", async () => await Open())); else if (here) p.Children.Add(Go("Зчитати картки з гри", async () => await _w.ReadCards(H)));
            _body.Children.Add(Scroll(p)); p.Rise();
        }
        Button Go(string t, Action a) { var b = new Button { Content = t, Style = R<Style>("Primary"), HorizontalAlignment = HorizontalAlignment.Left }; b.Click += (s, e) => a(); return b; }

        // ---------- the hero in motion ----------
        Stage _stage; string _form = ""; readonly WrapPanel _moves = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center }; readonly StackPanel _forms = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center }; int _turn;
        static readonly Dictionary<string, string> Moves = new Dictionary<string, string> { { "attack", "Атака" }, { "attack_heavy", "Сильний удар" }, { "cast", "Навичка" }, { "power", "Талант" }, { "hurt", "Поранення" }, { "die", "Загибель" }, { "shiv", "Кидок" } };
        GClip Clip(string n) => _g.Data.clips.FirstOrDefault(c => c.name == n);
        /// <summary>Endings of the standing animations: "" and, for example, "_b".</summary>
        List<string> Forms => _g.Data.clips.Where(c => c.name.StartsWith("idle_loop")).Select(c => c.name.Substring(9)).OrderBy(x => x.Length).ToList();
        string FormOf(string clip) => Forms.Where(f => f != "" && clip.EndsWith(f)).OrderByDescending(f => f.Length).FirstOrDefault() ?? "";

        Grid MakeStage()
        {
            var g = new Grid { Margin = new Thickness(38, 0, 0, 20) }; g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); g.RowDefinitions.Add(new RowDefinition()); g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var c = _v.Tint; var light = new Border { CornerRadius = new CornerRadius(18), Background = CardView.Freeze(new RadialGradientBrush(Color.FromArgb(105, c.R, c.G, c.B), Color.FromArgb(0, c.R, c.G, c.B)) { Center = new Point(.5, .55), GradientOrigin = new Point(.5, .55), RadiusX = .5, RadiusY = .45 }) }; SetRowSpan(light, 3); g.Children.Add(light);
            _stage = new Stage { Cursor = Cursors.Hand, ClipToBounds = false }; AutomationProperties.SetName(_stage, H.name); SetRow(_stage, 1); g.Children.Add(_stage); g.Children.Add(_forms); SetRow(_moves, 2); g.Children.Add(_moves);
            var note = Text("", 13.5, "Dim"); note.HorizontalAlignment = HorizontalAlignment.Center; note.VerticalAlignment = VerticalAlignment.Center; var bar = new ProgressBar { Width = 220, Margin = new Thickness(0, 10, 0, 0) }; var wait = Stack(note, bar); wait.HorizontalAlignment = HorizontalAlignment.Center; wait.VerticalAlignment = VerticalAlignment.Center; SetRow(wait, 1); g.Children.Add(wait);
            _stage.MouseLeftButtonDown += (s, e) => { var a = _g.Data.clips.Where(x => x.name.StartsWith("attack") && FormOf(x.name) == _form).ToList(); if (a.Count > 0) _ = Play(a[++_turn % a.Count].name); };
            _ = Motion(note, wait, bar); return g;
        }
        async Task Motion(TextBlock note, UIElement wait, ProgressBar bar)
        {
            try
            {
                if (_g.Data.clips.Count == 0) { note.Text = ""; bar.Visibility = Visibility.Collapsed; Still(); return; }
                note.Text = "Завантажую анімації…"; bar.IsIndeterminate = true; await _g.LoadMotion(H, (t, p) => Dispatcher.Invoke(() => { bar.IsIndeterminate = p < 0; bar.Value = Math.Max(0, p); }));
                if (!_g.HasMotion) { wait.Visibility = Visibility.Collapsed; Still(); return; }
                var idle = Forms.Select(f => Clip("idle_loop" + f)).ToList(); if (idle.Count > 0) { _stage.NeedUp = idle.Max(c => c.y); _stage.NeedSide = idle.Max(c => Math.Max(c.x, c.w - c.x)); }
                if (Forms.Count > 1) foreach (var f in Forms)
                    {
                        string n; if (!_g.Data.about.forms.TryGetValue(f == "" ? "base" : f, out n)) n = f == "" ? "Звичайна форма" : "Інша форма";
                        var b = new RadioButton { Content = n, GroupName = "form", IsChecked = f == "", Tag = f, FontSize = 14, Padding = new Thickness(18, 8, 18, 8) }; b.Checked += (s, e) => { if (_form != f) _ = Become(f); }; _forms.Children.Add(b);
                    }
                ShowMoves(); await Play(null); wait.Visibility = Visibility.Collapsed; _stage.Rise(0, 26, 500);
            }
            catch (Exception e) { Files.Log("motion " + H.id + ": " + e); note.Text = "Анімації не завантажилися."; bar.Visibility = Visibility.Collapsed; }
        }
        void Still() { var p = _w.HeroPicture(H); if (p == null) return; var i = new Border { CornerRadius = new CornerRadius(14), Background = new ImageBrush(p) { Stretch = Stretch.UniformToFill }, Margin = new Thickness(0, 10, 0, 10), MaxHeight = 420 }; SetRow(i, 1); ((Grid)_stage.Parent).Children.Add(i); }
        void ShowMoves()
        {
            _moves.Children.Clear(); int i = 0; var skip = new HashSet<string>(_g.Data.about.enter.Values);
            foreach (var c in _g.Data.clips.Where(c => !c.loop && !skip.Contains(c.name) && FormOf(c.name) == _form))
            {
                string key = _form == "" ? c.name : c.name.Substring(0, c.name.Length - _form.Length), n; if (!_g.Data.about.clips.TryGetValue(key, out n) && !Moves.TryGetValue(key, out n)) n = key;
                var b = new Button { Content = n, Margin = new Thickness(0, 0, 6, 6), Padding = new Thickness(13, 7, 13, 7), FontSize = 13 }; b.Click += (s, e) => _ = Play(c.name); _moves.Children.Add(b); b.Rise(25 * i++, 8, 220);
            }
        }
        async Task Become(string f) { string how; bool has = _g.Data.about.enter.TryGetValue(f == "" ? "base" : f, out how) && Clip(how) != null; _form = f; ShowMoves(); await Play(has ? how : null); }
        int _order;
        async Task Play(string clip)
        {
            int me = ++_order; var form = _form; var idle = Clip("idle_loop" + form) ?? _g.Data.clips.FirstOrDefault(c => c.loop) ?? _g.Data.clips[0]; var c1 = clip == null ? idle : Clip(clip);
            try
            {
                var f = await _g.Frames(c1); if (me != _order || _gone) return; if (c1 == idle) { _stage.Play(f, c1, true); return; }
                var next = _g.Frames(idle); bool die = c1.name.StartsWith("die");
                _stage.Play(f, c1, false, async () => { if (die) await Task.Delay(700); var i = await next; if (me == _order && !_gone) _stage.Play(i, idle, true); });
            }
            catch (Exception e) { Files.Log("clip " + c1.name + ": " + e.Message); }
        }

        // ---------- overview ----------
        FrameworkElement AboutPage()
        {
            var d = _g.Data; var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.12, GridUnitType.Star) }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 380 }); g.Children.Add(MakeStage());
            var p = new StackPanel { Margin = new Thickness(34, 0, 28, 30) }; p.Children.Add(new TextBlock { Text = CardView.Plain(d.description), FontSize = 17, LineHeight = 26 });
            if (d.about.story != "") p.Children.Add(new TextBlock { Text = d.about.story, FontSize = 14.5, LineHeight = 23, Foreground = R<Brush>("Dim"), Margin = new Thickness(0, 10, 0, 0) });
            var stats = new WrapPanel { Margin = new Thickness(0, 18, 0, 0) }; foreach (var s in new[] { new[] { d.hp + "", "ОЗ" }, new[] { d.energy + "", "енергії за хід" }, new[] { d.gold + "", "золота" }, new[] { d.cards.Count + "", "карток" } }) { var a = Text(s[0], 24); a.FontWeight = FontWeights.SemiBold; stats.Children.Add(new Border { Margin = new Thickness(0, 0, 30, 0), Child = Stack(a, Text(s[1], 13, "Dim")) }); } p.Children.Add(stats);
            foreach (var t in d.about.mechanics) { p.Children.Add(Title(t.title)); var x = _v.Rich(t.text, 14.5); x.LineHeight = 22; p.Children.Add(x); }
            if (d.deck.Count > 0)
            {
                p.Children.Add(Title("Стартова колода")); var row = new WrapPanel();
                foreach (var l in d.deck)
                {
                    var c = d.cards.FirstOrDefault(x => x.id == l.id); if (c == null) continue; var b = new Button { Style = R<Style>("Quiet"), Padding = new Thickness(0), Margin = new Thickness(6, 6, 12, 6), ToolTip = c.name, Content = Stack(new Viewbox { Width = 118, Height = 166, Child = _v.Card(c, false, 240), Margin = new Thickness(6) }, new TextBlock { Text = "×" + l.count, FontSize = 14, HorizontalAlignment = HorizontalAlignment.Center, Foreground = R<Brush>("Dim") }) };
                    AutomationProperties.SetName(b, c.name); b.Click += (s, e) => Detail(d.deck.Select(k => d.cards.FirstOrDefault(y => y.id == k.id)).Where(y => y != null).ToList(), c, false); row.Children.Add(b);
                }
                p.Children.Add(row);
            }
            var relics = d.start_relics.Select(id => d.relics.FirstOrDefault(r => r.id == id)).Where(r => r != null).ToList(); if (relics.Count > 0) { p.Children.Add(Title("Стартова реліквія")); foreach (var r in relics) p.Children.Add(Item(r, false)); }
            var words = Keywords(); if (words.Count > 0)
            {
                p.Children.Add(Title("Ключові слова"));
                foreach (var k in words)
                {
                    var name = new TextBlock { Text = k.Key.title, FontWeight = FontWeights.SemiBold, FontSize = 14.5, Foreground = R<Brush>("Gold") }; var n = Text(Words.Many(k.Value, "картка", "картки", "карток") + " →", 13, "Dim"); DockPanel.SetDock(n, Dock.Right); var body = _v.Rich(k.Key.text, 13.5); body.Margin = new Thickness(0, 3, 0, 0); body.LineHeight = 20;
                    var b = new Button { Style = R<Style>("Quiet"), HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(12, 9, 12, 9), Margin = new Thickness(-12, 0, 0, 2), Content = Stack(new DockPanel { Children = { n, name } }, body) }; AutomationProperties.SetName(b, k.Key.title); b.Click += (s, e) => { _word = k.Key.title; Choose("cards"); if (_grid != null) Filter(); }; p.Children.Add(b);
                }
            }
            var v = Scroll(p); SetColumn(v, 1); g.Children.Add(v); return g;
        }
        List<KeyValuePair<Tip, int>> Keywords() => _g.Data.cards.SelectMany(c => c.tips.GroupBy(t => t.title).Select(t => t.First())).Where(t => _g.Data.cards.All(c => c.name != t.title)).GroupBy(t => t.title).OrderByDescending(t => t.Count()).Select(t => new KeyValuePair<Tip, int>(t.First(), t.Count())).ToList();

        // ---------- cards ----------
        FlowPanel _grid; readonly Dictionary<GCard, Border> _tiles = new Dictionary<GCard, Border>(); List<GCard> _shown = new List<GCard>(); ScrollViewer _cardScroll; TextBlock _count; Button _wordChip; TextBlock _none;
        readonly HashSet<string> _types = new HashSet<string>(), _rarities = new HashSet<string>(), _costs = new HashSet<string>(); string _sort = "rarity", _word = ""; bool _down, _up; TextBox _find;
        static string CostKey(GCard c) { int n; return c.cost == "X" ? "X" : int.TryParse(c.cost, out n) ? n >= 3 ? "3+" : c.cost : "–"; }
        const double K = .78;

        FrameworkElement CardsPage()
        {
            var g = new DockPanel { LastChildFill = true }; var top = new StackPanel { Margin = new Thickness(38, 0, 28, 6) }; DockPanel.SetDock(top, Dock.Top); g.Children.Add(top);
            var one = new DockPanel { Margin = new Thickness(0, 0, 0, 10) }; _find = new TextBox { Width = 250, Tag = "Пошук за назвою чи текстом", Margin = new Thickness(0, 0, 18, 0) }; AutomationProperties.SetName(_find, "Пошук карток"); one.Children.Add(_find);
            _find.TextChanged += (s, e) => Filter(); _find.KeyDown += (s, e) => { if (e.Key == Key.Escape && _find.Text != "") { _find.Clear(); e.Handled = true; } };
            var up = new CheckBox { Content = "Показати поліпшення", VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(up, Dock.Right); up.Turned(() => { _up = up.IsChecked == true; Redraw(); }); one.Children.Add(up);
            var sort = new WrapPanel { VerticalAlignment = VerticalAlignment.Center }; var say = Text("Сортувати:", 13, "Dim"); say.VerticalAlignment = VerticalAlignment.Center; say.Margin = new Thickness(0, 0, 10, 0); sort.Children.Add(say); var all = new List<RadioButton>();
            foreach (var o in new[] { new[] { "rarity", "Рідкість" }, new[] { "type", "Тип" }, new[] { "cost", "Вартість" }, new[] { "name", "А – Я" } })
            {
                var b = new RadioButton { GroupName = "sort", Tag = o, Content = o[1], IsChecked = o[0] == _sort, Margin = new Thickness(0, 0, 6, 0), ToolTip = "Натисни ще раз, щоб змінити напрямок" }; all.Add(b);
                AutomationProperties.SetName(b, o[1]); bool just = false; Action mark = () => { foreach (var x in all) { var y = (string[])x.Tag; x.Content = y[1] + (y[0] == _sort ? _down ? "  ↓" : "  ↑" : ""); } Filter(); };
                b.Checked += (s, e) => { just = true; _sort = o[0]; _down = false; mark(); }; b.PreviewMouseLeftButtonDown += (s, e) => just = false; b.PreviewKeyDown += (s, e) => just = false; b.Click += (s, e) => { if (!just) { _down = !_down; mark(); } }; sort.Children.Add(b); if (o[0] == _sort) b.Content = o[1] + "  ↑";
            }
            one.Children.Add(sort); top.Children.Add(one);
            var two = new WrapPanel(); top.Children.Add(two); var d = _g.Data.cards;
            Chips(two, _types, Enumerable.Range(0, Words.Types.GetLength(0)).Select(i => Words.Types[i, 0]).Where(k => d.Any(c => c.type == k)).ToList(), k => Words.Types[Words.Order(Words.Types, k), 2]);
            Chips(two, _rarities, d.Select(c => c.rarity).Distinct().OrderBy(k => Words.Order(Words.Rarities, k)).ToList(), k => { int i = Words.Order(Words.Rarities, k); return i < 99 ? Words.Rarities[i, 2] : k; }, k => CardView.RarityColor(k));
            Chips(two, _costs, d.Select(CostKey).Distinct().OrderBy(k => k == "X" ? "8" : k == "–" ? "9" : k).ToList(), k => k == "–" ? "Без вартості" : k);
            _wordChip = new Button { Padding = new Thickness(12, 6, 12, 6), FontSize = 13, Margin = new Thickness(0, 0, 6, 6), ToolTip = "Прибрати цей фільтр" }; _wordChip.Click += (s, e) => { _word = ""; Filter(); }; two.Children.Add(_wordChip); _count = Text("", 13, "Dim"); _count.Margin = new Thickness(4, 7, 0, 0); two.Children.Add(_count);
            _grid = new FlowPanel { ItemW = CardView.W * K + 14, ItemH = CardView.H * K + 14, Gap = 14, Margin = new Thickness(38, 12, 24, 30) }; _none = Text("Жодна картка не підходить під ці фільтри.", 15, "Dim"); _none.HorizontalAlignment = HorizontalAlignment.Center; _none.Margin = new Thickness(0, 60, 0, 0); _none.Visibility = Visibility.Collapsed;
            _cardScroll = Scroll(new Grid { Children = { _grid, _none } }); g.Children.Add(_cardScroll); _ = Fill(); return g;
        }
        void Chips(Panel to, HashSet<string> set, List<string> keys, Func<string, string> name, Func<string, Color> dot = null)
        {
            if (keys.Count < 2) return;
            foreach (var k in keys)
            {
                object c = name(k); if (dot != null) c = new StackPanel { Orientation = Orientation.Horizontal, Children = { new Border { Width = 9, Height = 9, CornerRadius = new CornerRadius(4.5), Background = new SolidColorBrush(dot(k)), Margin = new Thickness(0, 1, 7, 0) }, new ContentPresenter { Content = name(k) } } };
                var b = new ToggleButton { Style = R<Style>("Chip"), Content = c }; AutomationProperties.SetName(b, name(k)); b.Turned(() => { if (b.IsChecked == true) set.Add(k); else set.Remove(k); Filter(); }); to.Children.Add(b);
            }
            ((FrameworkElement)to.Children[to.Children.Count - 1]).Margin = new Thickness(0, 0, 22, 6);
        }
        /// <summary>Pictures are read in the background and the cards appear in small groups, so that the window never freezes.</summary>
        async Task Fill()
        {
            var order = Sorted(); var g = _g; await Task.Run(() => System.Threading.Tasks.Parallel.ForEach(order, new ParallelOptions { MaxDegreeOfParallelism = 3 }, c => g.Picture(c.img, 420))); int n = 0;
            foreach (var c in order)
            {
                if (_gone) return; double dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
                var box = new CardBox { Width = CardView.W * K, Height = CardView.H * K, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Child = _v.Card(c, _up), CacheMode = new BitmapCache { RenderAtScale = dpi * 1.05 } };
                var t = new Border { Background = Brushes.Transparent, Child = box, Cursor = Cursors.Hand, Focusable = true, FocusVisualStyle = R<Style>("Focus") }; AutomationProperties.SetName(t, c.name + "." + CardView.PriceWords(c, false) + " " + CardView.Plain(c.text)); t.Grow(box, 1.055); t.MouseEnter += (s, e) => Panel.SetZIndex(t, 1); t.MouseLeave += (s, e) => Panel.SetZIndex(t, 0);
                t.Clicked(() => Detail(_shown, c, _up)); t.KeyDown += (s, e) => { if (e.Key == Key.Enter || e.Key == Key.Space) { Detail(_shown, c, _up); e.Handled = true; } };
                _tiles[c] = t; _grid.Children.Add(t); if (++n % 7 == 0) { Filter(); await Dispatcher.Yield(DispatcherPriority.Background); }
            }
            Filter();
        }
        List<GCard> Sorted()
        {
            Func<GCard, int> type = c => Words.Order(Words.Types, c.type), rare = c => Words.Order(Words.Rarities, c.rarity), cost = c => { int n; return c.cost == "X" ? 50 : int.TryParse(c.cost, out n) ? n : 60; }; var by = StringComparer.Create(new System.Globalization.CultureInfo("uk-UA"), true); var l = _g.Data.cards; IOrderedEnumerable<GCard> o;
            switch (_sort) { case "type": o = l.OrderBy(type).ThenBy(rare).ThenBy(cost); break; case "cost": o = l.OrderBy(cost).ThenBy(type).ThenBy(rare); break; case "name": o = l.OrderBy(c => c.name, by); break; default: o = l.OrderBy(rare).ThenBy(type).ThenBy(cost); break; }
            var r = o.ThenBy(c => c.name, by).ToList(); if (_down) r.Reverse(); return r;
        }
        void Filter()
        {
            var q = _find.Text.Trim(); Func<string, bool> has = s => CardView.Plain(s).IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0;
            _shown = Sorted().Where(c => (_types.Count == 0 || _types.Contains(c.type)) && (_rarities.Count == 0 || _rarities.Contains(c.rarity)) && (_costs.Count == 0 || _costs.Contains(CostKey(c))) && (_word == "" || c.tips.Concat(c.tips_up).Any(t => t.title == _word)) && (q == "" || has(c.name) || has(_up ? c.text_up : c.text) || has(CardView.PriceWords(c, _up && c.can_upgrade)))).ToList();
            _wordChip.Visibility = _word == "" ? Visibility.Collapsed : Visibility.Visible; _wordChip.Content = _word + "  ✕"; _count.Text = Words.Many(_shown.Count, "картка", "картки", "карток"); _none.Visibility = _shown.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            _grid.Show(_shown.Where(_tiles.ContainsKey).Select(c => (UIElement)_tiles[c]));
        }
        int _drawing;
        async void Redraw()
        {
            int i = 0, me = ++_drawing; foreach (var c in _shown.Concat(_tiles.Keys.Except(_shown)).ToList()) { Border t; if (!_tiles.TryGetValue(c, out t) || !c.can_upgrade) continue; var b = (Viewbox)t.Child; b.Child = _v.Card(c, _up); if (_shown.Contains(c)) b.To(OpacityProperty, 1, 260, .25); if (++i % 6 == 0) { await Dispatcher.Yield(DispatcherPriority.Background); if (me != _drawing || _gone) return; } }
            if (_find.Text != "") Filter();
        }

        // ---------- one card, large ----------
        void Detail(List<GCard> list, GCard c, bool up)
        {
            int at = Math.Max(0, list.IndexOf(c)); var g = new Grid { MaxWidth = 1010, Margin = new Thickness(20) }; g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var show = new ContentControl { Focusable = false, Margin = new Thickness(26, 10, 26, 10), VerticalAlignment = VerticalAlignment.Center }; SetColumn(show, 1); g.Children.Add(show); var side = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Width = 350 }; var sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Content = side, VerticalAlignment = VerticalAlignment.Center }; SetColumn(sv, 2); g.Children.Add(sv);
            Action<int> draw = null; Func<string, int, Button> arrow = (t, step) => { var b = new Button { Content = t, FontSize = 20, Width = 46, Height = 46, Padding = new Thickness(0), VerticalAlignment = VerticalAlignment.Center, ToolTip = step < 0 ? "Попередня (←)" : "Наступна (→)", Visibility = list.Count > 1 ? Visibility.Visible : Visibility.Hidden }; AutomationProperties.SetName(b, (string)b.ToolTip); b.Click += (s, e) => draw(step); return b; };
            g.Children.Add(arrow("←", -1)); var next = arrow("→", 1); SetColumn(next, 3); next.Margin = new Thickness(26, 0, 0, 0); g.Children.Add(next);
            draw = step =>
            {
                at = (at + step + list.Count) % list.Count; c = list[at]; double size = Math.Min(1.42, Math.Max(.9, (_w.ActualHeight - 130) / CardView.H)); var view = new Viewbox { Width = CardView.W * size, Height = CardView.H * size, Child = _v.Card(c, up, 560) }; show.Content = new Border { Padding = new Thickness(18), Child = view };
                if (step == 0) ((UIElement)show.Content).Rise(0, 20, 280); else ((UIElement)show.Content).SlideIn(step * 60);
                side.Children.Clear(); side.Children.Add(new TextBlock { Text = c.name.TrimEnd('+') + (up && c.can_upgrade ? "+" : ""), FontFamily = R<FontFamily>("Big"), FontSize = 27, FontWeight = FontWeights.Bold });
                var facts = new[] { Words.Rarity(c.rarity), Words.Type(c.type).ToLower(), Words.Target(c.target), c.mp ? "лише в мережевій грі" : "" }.Where(x => x != ""); side.Children.Add(new TextBlock { Text = string.Join(" · ", facts), FontSize = 14, Foreground = new SolidColorBrush(CardView.RarityColor(c.rarity)), Margin = new Thickness(0, 4, 0, 16) });
                if (c.can_upgrade) { var sw = new CheckBox { Content = "Поліпшена", IsChecked = up, Margin = new Thickness(0, 0, 0, 16), HorizontalAlignment = HorizontalAlignment.Left }; sw.Turned(() => { up = sw.IsChecked == true; draw(0); }); side.Children.Add(sw); } else side.Children.Add(Text("Цю картку не можна поліпшити.", 13.5, "Dim"));
                int i = 0; foreach (var t in up ? c.tips_up : c.tips) { var x = _v.Rich(t.text, 14, null, R<Brush>("Text")); x.LineHeight = 21; x.Margin = new Thickness(0, 4, 0, 0); var b = new Border { Background = R<Brush>("Raised"), CornerRadius = new CornerRadius(10), Padding = new Thickness(15, 11, 15, 13), Margin = new Thickness(0, 0, 0, 8), Child = Stack(new TextBlock { Text = t.title, FontWeight = FontWeights.SemiBold, Foreground = R<Brush>("Gold"), FontSize = 14.5 }, x) }; side.Children.Add(b); if (step != 0) b.Rise(40 + 35 * i++, 8, 240); }
            };
            _w.ShowModal(g, k => { if (list.Count < 2 || k != Key.Left && k != Key.Right) return false; draw(k == Key.Left ? -1 : 1); return true; }); draw(0);
        }

        // ---------- relics and potions ----------
        FrameworkElement ItemsPage()
        {
            var p = new StackPanel { Margin = new Thickness(38, 0, 28, 30) }; int i = 0;
            foreach (var part in new[] { new { T = "Реліквії", L = _g.Data.relics, P = false }, new { T = "Зілля", L = _g.Data.potions, P = true } })
            {
                if (part.L.Count == 0) continue; var h = Title(part.T); h.FontSize = 19; if (p.Children.Count == 0) h.Margin = new Thickness(0, 0, 0, 12); p.Children.Add(h); var grid = new UniformGrid { Columns = 2 }; grid.SizeChanged += (s, e) => grid.Columns = e.NewSize.Width > 1350 ? 3 : e.NewSize.Width > 760 ? 2 : 1;
                foreach (var r in part.L.OrderBy(x => x.rarity == "Starter" ? -1 : Words.Order(Words.Rarities, x.rarity))) { var e = Item(r, part.P); e.Margin = new Thickness(0, 0, 12, 12); grid.Children.Add(e); e.Rise(Math.Min(300, 30 * i++)); }
                p.Children.Add(grid);
            }
            return Scroll(p);
        }
        Border Item(GItem r, bool potion)
        {
            var d = new DockPanel(); var pic = _g.Picture(r.img, 192); var hold = new Grid { Width = 82, Height = 82, Margin = new Thickness(0, 0, 16, 0), VerticalAlignment = VerticalAlignment.Top }; DockPanel.SetDock(hold, Dock.Left); d.Children.Add(hold); var img = new Image { Source = pic }; RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality); hold.Children.Add(img);
            var t = _v.Rich(r.text, 14); t.LineHeight = 21; t.Margin = new Thickness(0, 6, 0, 0); var s = Stack(new TextBlock { Text = r.name, FontSize = 16.5, FontWeight = FontWeights.SemiBold }, new TextBlock { Text = potion ? Words.Potion(r.rarity) : Words.Rarity(r.rarity), FontSize = 13, Foreground = new SolidColorBrush(CardView.RarityColor(r.rarity)) }, t);
            if (!string.IsNullOrWhiteSpace(r.flavor)) s.Children.Add(new TextBlock { Text = CardView.Plain(r.flavor), FontStyle = FontStyles.Italic, FontSize = 13, Foreground = R<Brush>("Dim"), Margin = new Thickness(0, 8, 0, 0) }); d.Children.Add(s);
            var b = new Border { Background = R<Brush>("Panel"), CornerRadius = new CornerRadius(12), Padding = new Thickness(16), Child = d }; if (r.tips.Count > 0) { var tip = new StackPanel(); foreach (var x in r.tips) { tip.Children.Add(new TextBlock { Text = x.title, FontWeight = FontWeights.SemiBold, Foreground = R<Brush>("Gold") }); var y = _v.Rich(x.text, 13); y.Margin = new Thickness(0, 2, 0, 6); tip.Children.Add(y); } b.ToolTip = tip; }
            b.Grow(img, 1.12); return b;
        }

        // for pictures of the window: --shot <png> hero <id> [cards|items|card|beast|...]
        public async Task Script(string[] a)
        {
            if (a.Contains("read")) await _w.ReadCards(H);
            for (int i = 0; i < 100 && _g == null; i++) await Task.Delay(100); if (_g == null) return; if (a.Contains("cards") || a.Contains("card") || a.Contains("find")) Choose("cards"); if (a.Contains("items")) Choose("items"); await Task.Delay(1800);
            if (a.Contains("up")) { _up = true; Redraw(); } if (a.Contains("find")) { _find.Text = "кров"; _sort = "cost"; Filter(); } if (a.Contains("card")) Detail(_shown, _shown[Math.Min(30, _shown.Count - 1)], a.Contains("up")); if (a.Contains("beast")) { ((RadioButton)_forms.Children[1]).IsChecked = true; await Task.Delay(1500); }
            if (a.Contains("perf"))
            {
                var gaps = new List<double>(); TimeSpan last = TimeSpan.Zero; EventHandler t = (s, e) => { var n = ((RenderingEventArgs)e).RenderingTime; if (n != last && last != TimeSpan.Zero) gaps.Add((n - last).TotalMilliseconds); last = n; };
                Func<string, Func<Task>, Task> run = async (n, w) => { gaps.Clear(); last = TimeSpan.Zero; CompositionTarget.Rendering += t; await w(); CompositionTarget.Rendering -= t; if (gaps.Count > 0) Files.Log($"perf {n}: {gaps.Count} frames, mean {gaps.Average():0.0} ms, worst {gaps.Max():0} ms, over 34 ms: {gaps.Count(x => x > 34)}"); };
                await run("hero", () => Task.Delay(1500)); _pages.Remove("cards"); _tiles.Clear(); await run("open cards", async () => { Choose("cards"); await Task.Delay(2500); });
                await run("sort", async () => { foreach (var k in new[] { "cost", "name", "rarity" }) { _sort = k; Filter(); await Task.Delay(600); } }); await run("upgrade", async () => { _up = !_up; Redraw(); await Task.Delay(700); });
                await run("scroll", async () => { for (int i = 0; i < 120; i++) { _cardScroll.ScrollToVerticalOffset(i * 30); await Task.Delay(8); } }); await run("card", async () => { Detail(_shown, _shown[5], false); await Task.Delay(700); });
            }
            if (a.Contains("hit")) { await Play("attack" + _form); await Task.Delay(360); } if (a.Contains("end")) ((ScrollViewer)((Grid)_pages["about"]).Children[1]).ScrollToEnd(); await Task.Delay(700);
        }
    }
}
