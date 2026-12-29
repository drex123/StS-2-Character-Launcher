using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace Sts2Launcher
{
    /// <summary>The names the game uses.</summary>
    public static class Words
    {
        static string Of(string[,] t, string k, int col = 1) { for (int i = 0; i < t.GetLength(0); i++) if (t[i, 0] == k) return t[i, col]; return k; }
        public static readonly string[,] Types = { { "Attack", "Атака", "Атаки" }, { "Skill", "Навичка", "Навички" }, { "Power", "Талант", "Таланти" }, { "Status", "Статус", "Статуси" }, { "Curse", "Прокляття", "Прокляття" }, { "Quest", "Завдання", "Завдання" } };
        public static readonly string[,] Rarities = { { "Basic", "Стартова", "Стартові" }, { "Common", "Звичайна", "Звичайні" }, { "Uncommon", "Незвичайна", "Незвичайні" }, { "Rare", "Рідкісна", "Рідкісні" }, { "Ancient", "Прадавня", "Прадавні" }, { "Event", "Подієва", "Подієві" }, { "Token", "Жетонна", "Жетонні" }, { "Status", "Статусна", "Статусні" }, { "Curse", "Прокляття", "Прокляття" }, { "Quest", "Завдання", "Завдання" }, { "Starter", "Стартова", "Стартові" }, { "Shop", "Магазинна", "Магазинні" } };
        static readonly string[,] Potions = { { "Common", "Звичайне" }, { "Uncommon", "Незвичайне" }, { "Rare", "Рідкісне" }, { "Event", "Подієве" }, { "Token", "Жетонне" } };
        static readonly string[,] Targets = { { "Self", "на себе" }, { "AnyEnemy", "один ворог" }, { "AllEnemies", "усі вороги" }, { "RandomEnemy", "випадковий ворог" }, { "AnyAlly", "союзник" }, { "AllAllies", "усі союзники" }, { "AnyPlayer", "гравець" }, { "None", "" } };
        public static string Type(string k) => Of(Types, k); public static string Rarity(string k) => Of(Rarities, k); public static string Potion(string k) => Of(Potions, k);
        public static string Target(string k) { var t = Of(Targets, k); return t == k ? "" : t; }
        public static int Order(string[,] t, string k) { for (int i = 0; i < t.GetLength(0); i++) if (t[i, 0] == k) return i; return 99; }
        public static string Many(int n, string one, string few, string many) => n + " " + (n % 10 == 1 && n % 100 != 11 ? one : n % 10 >= 2 && n % 10 <= 4 && (n % 100 < 10 || n % 100 >= 20) ? few : many);
    }

    /// <summary>Everything drawn from the data of one character: texts with colours and icons, cards.</summary>
    public class CardView
    {
        readonly Gallery _g; readonly Color _tint; readonly Brush _body, _orb; readonly BitmapSource _star, _energy, _energyText;
        public Color Tint => _tint;
        public CardView(Gallery g)
        {
            _g = g; _tint = ParseColor(g.Data.color, Color.FromRgb(0xE2, 0x3B, 0x5E));
            _body = Freeze(new LinearGradientBrush(Mix(_tint, Color.FromRgb(38, 31, 46), .72), Mix(_tint, Color.FromRgb(20, 17, 26), .86), 90));
            _orb = Freeze(new RadialGradientBrush(Mix(_tint, Colors.White, .35), Mix(_tint, Colors.Black, .45)) { GradientOrigin = new Point(.35, .3) });
            var hero = (g.Data.id ?? "").ToLowerInvariant(); if (hero == "kaidannyk" || hero == "upyr") { _energy = Own(hero); _energyText = Own(hero + "_text"); }
            // a character may bring its own picture for the second resource
            var own = g.Data.icons.Where(k => !k.Key.Contains("/sprite_fonts/")).Select(k => k.Value).FirstOrDefault(); _star = own == null ? null : g.Picture(own, 64);
        }
        /// <summary>The energy of a hero that has its own picture for it (folder energy).</summary>
        static BitmapSource Own(string n) { var i = new BitmapImage(new Uri("pack://application:,,,/STS2-Launcher;component/energy/" + n + ".png")); i.Freeze(); return i; }
        public static Brush Freeze(Brush b) { b.Freeze(); return b; }
        public static Color Mix(Color a, Color b, double k) => Color.FromRgb((byte)(a.R + (b.R - a.R) * k), (byte)(a.G + (b.G - a.G) * k), (byte)(a.B + (b.B - a.B) * k));
        public static Color ParseColor(string s, Color other) { try { return Regex.IsMatch(s ?? "", "^#[0-9a-fA-F]{6}$") ? (Color)ColorConverter.ConvertFromString(s) : other; } catch { return other; } }
        static readonly Brush TextB = Solid("#F3EEF6"), GoldB = Solid("#F2C661"), GreenB = Solid("#7FE08A"), BlueB = Solid("#79C7F2"), RedB = Solid("#FF7B7B"), PurpleB = Solid("#CFA0FF"), Dark = Solid("#17121D");
        static Brush Solid(string c) => Freeze(new SolidColorBrush((Color)ColorConverter.ConvertFromString(c)));
        public static Color RarityColor(string r)
        {
            switch (r) { case "Uncommon": return Color.FromRgb(0x4B, 0xA8, 0xD8); case "Rare": return Color.FromRgb(0xE2, 0xAA, 0x3C); case "Ancient": return Color.FromRgb(0xA9, 0x6B, 0xE8); case "Common": return Color.FromRgb(0x9A, 0x98, 0xA8); case "Shop": return Color.FromRgb(0x57, 0xB9, 0x8C); case "Event": return Color.FromRgb(0x6F, 0xBF, 0x73); default: return Color.FromRgb(0x7B, 0x74, 0x84); }
        }

        // ---------- texts ----------
        struct Bit { public string Text; public Brush Color; public string Img; public bool New; }
        static readonly Regex Token = new Regex(@"\[img[^\]]*\]([^\[]+)\[/img\]|\[(/?)([a-z_]+)[^\]]*\]|(\r?\n)|([^\s\[]+)|([^\S\n]+)|(\[)", RegexOptions.Compiled);
        static List<Bit> Bits(string s)
        {
            var l = new List<Bit>(); var colors = new Stack<Brush>();
            foreach (Match m in Token.Matches(s ?? ""))
            {
                if (m.Groups[1].Success) { l.Add(new Bit { Text = "", Img = m.Groups[1].Value }); continue; }
                if (m.Groups[3].Success)
                {
                    Brush b; switch (m.Groups[3].Value) { case "gold": b = GoldB; break; case "green": b = GreenB; break; case "blue": case "aqua": b = BlueB; break; case "red": b = RedB; break; case "purple": case "pink": b = PurpleB; break; default: continue; }
                    if (m.Groups[2].Value == "/") { if (colors.Count > 0) colors.Pop(); } else colors.Push(b); continue;
                }
                l.Add(new Bit { Text = m.Groups[4].Success ? "\n" : m.Value, Color = colors.Count > 0 ? colors.Peek() : null });
            }
            return l;
        }
        public static string Plain(string s) => string.Concat(Bits(s).Select(b => b.Text));
        /// <summary>Marks the words of the upgraded text that the base text does not have.</summary>
        static void Mark(List<Bit> now, List<Bit> old)
        {
            Func<Bit, string> key = b => b.Img ?? b.Text; int n = now.Count, m = old.Count; var t = new int[n + 1, m + 1];
            for (int i = n - 1; i >= 0; i--) for (int j = m - 1; j >= 0; j--) t[i, j] = key(now[i]) == key(old[j]) ? t[i + 1, j + 1] + 1 : Math.Max(t[i + 1, j], t[i, j + 1]);
            for (int i = 0, j = 0; i < n;)
                if (j < m && key(now[i]) == key(old[j])) { i++; j++; }
                else if (j < m && t[i, j + 1] >= t[i + 1, j]) j++;
                else { var b = now[i]; b.New = true; now[i++] = b; }
        }
        public TextBlock Rich(string text, double size, string before = null, Brush basic = null)
        {
            var t = new TextBlock { FontSize = size, TextWrapping = TextWrapping.Wrap, Foreground = basic ?? TextB }; var bits = Bits(text); if (before != null) Mark(bits, Bits(before));
            foreach (var b in bits)
            {
                if (b.Img != null)
                {
                    string f; _g.Data.icons.TryGetValue(b.Img, out f); var pic = f == null ? null : _g.Picture(f, 64);
                    UIElement e = pic != null ? (UIElement)new Image { Source = pic, Height = size * 1.25, Margin = new Thickness(-size * .1, 0, -size * .18, -size * .22) } : b.Img.Contains("star") ? Star(size * 1.1) : _energyText != null ? new Image { Source = _energyText, Width = size * 1.2, Height = size * 1.2, Margin = new Thickness(1, -size * .1, 1, -size * .22) } : new Ellipse { Width = size, Height = size, Fill = _orb, Margin = new Thickness(1, 0, 1, -size * .12) };
                    t.Inlines.Add(new InlineUIContainer(e) { BaselineAlignment = BaselineAlignment.Baseline }); continue;
                }
                if (b.Text == "\n") { t.Inlines.Add(new LineBreak()); continue; }
                var r = new Run(b.Text); if (b.New && b.Text.Trim() != "") r.Foreground = GreenB; else if (b.Color != null) r.Foreground = b.Color; t.Inlines.Add(r);
            }
            return t;
        }
        static UIElement Star(double s)
        {
            var g = new StreamGeometry(); using (var c = g.Open()) for (int i = 0; i < 10; i++) { double a = Math.PI * (i / 5.0 - .5), r = i % 2 == 0 ? 1 : .45; var p = new Point(1 + r * Math.Cos(a), 1 + r * Math.Sin(a)); if (i == 0) c.BeginFigure(p, true, true); else c.LineTo(p, true, false); }
            g.Freeze(); return new Path { Data = g, Fill = GoldB, Width = s, Height = s, Stretch = Stretch.Uniform, Margin = new Thickness(1, 0, 1, -s * .12) };
        }

        // ---------- a card ----------
        public const double W = 260, H = 366;
        /// <summary>Attack: the picture ends in a point. Power: it is an arch. Everything else: a rectangle. As in the game.</summary>
        static Geometry Window(string type, double x, double y, double w, double h)
        {
            Geometry g;
            if (type == "Attack") g = Geometry.Parse(FormattableString.Invariant($"M{x},{y} H{x + w} V{y + h - 22} L{x + w / 2},{y + h} L{x},{y + h - 22} Z"));
            else if (type == "Power") g = Geometry.Parse(FormattableString.Invariant($"M{x},{y + h} V{y + 62} C{x},{y + 18} {x + w * .22},{y} {x + w / 2},{y} C{x + w * .78},{y} {x + w},{y + 18} {x + w},{y + 62} V{y + h} Z"));
            else g = new RectangleGeometry(new Rect(x, y, w, h), 5, 5);
            g.Freeze(); return g;
        }
        static void Put(Canvas c, FrameworkElement e, double x, double y, double w = double.NaN, double h = double.NaN) { Canvas.SetLeft(e, x); Canvas.SetTop(e, y); if (!double.IsNaN(w)) e.Width = w; if (!double.IsNaN(h)) e.Height = h; c.Children.Add(e); }
        static UIElement Number(string s, bool cheaper, double size) => new TextBlock { Text = s, FontSize = size, FontWeight = FontWeights.Bold, Foreground = cheaper ? GreenB : Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Effect = Shade };
        static readonly Effect Shade = MakeShade(); static Effect MakeShade() { var e = new DropShadowEffect { BlurRadius = 4, ShadowDepth = 1, Opacity = .85, Color = Colors.Black }; e.Freeze(); return e; }

        /// <summary>The badges in words: for the search and for screen readers.</summary>
        public static string PriceWords(GCard c, bool up)
        {
            Func<string, int, int, string> one = (name, a, b) => { int n = up ? b : a; return n == 0 ? "" : " " + name + " " + (n < 0 ? "X" : n.ToString()) + "."; };
            return one("Ціна в Ланцюгах:", c.chains, c.chains_up) + one("Ціна в Тиску:", c.steam, c.steam_up) + one("Набої:", c.ammo, c.ammo_up);
        }
        static readonly Dictionary<string, BitmapImage> Prices = new Dictionary<string, BitmapImage>();
        static BitmapImage Icon(string kind)
        {
            if (!Prices.TryGetValue(kind, out var icon)) { icon = new BitmapImage(new Uri("pack://application:,,,/STS2-Launcher;component/prices/" + kind + ".png")); icon.Freeze(); Prices[kind] = icon; }
            return icon;
        }
        // The second price stands where the game puts it: its middle is at 9,67 from the corner of the energy icon of 64 (here 61 wide, its corner at -19,-17). The heroes' mods use the same numbers.
        const double K = 61 / 64.0, SpotX = -19 + 9 * K, SpotY = -17 + 67 * K;
        /// <summary>w, h: the picture in units of the game; mx, my: the middle of its plate, in parts of the picture; low: how much lower the number is.</summary>
        static void Badge(Canvas canvas, UIElement picture, double w, double h, double mx, double my, double low, string price, bool cheaper, string label, ref double y)
        {
            w *= K; h *= K; var badge = new Grid { ToolTip = label == "" ? null : label + " · " + price }; badge.Children.Add(picture);
            var number = (TextBlock)Number(price, cheaper, price.Length > 1 ? 16 : 19.5); number.RenderTransform = new TranslateTransform(w * (mx - .5), h * (my - .5) + low * K);
            number.Effect = new DropShadowEffect { ShadowDepth = 0, BlurRadius = 4, Color = Colors.Black, Opacity = 1 }; badge.Children.Add(number);
            Put(canvas, badge, SpotX - w * mx, y - h * my, w, h); y += 54 * K;
        }
        static void Price(Canvas canvas, string kind, string label, int normal, int upgraded, bool up, ref double y)
        {
            int value = up ? upgraded : normal; if (value == 0) return;
            bool chain = kind == "chains", ammo = kind == "ammo"; double h = ammo ? 59 : chain ? 37.25 : 52;
            Badge(canvas, new Image { Source = Icon(kind), Stretch = Stretch.Fill }, chain ? h * 404 / 556 : h, h, ammo ? 104 / 192.0 : .5, ammo ? 110 / 192.0 : chain ? .5 : .483, 0, value < 0 ? "X" : value.ToString(), up && normal > value, label, ref y);
        }

        public FrameworkElement Card(GCard c, bool up, int picture = 420)
        {
            up &= c.can_upgrade; var rare = RarityColor(c.rarity); var edge = Freeze(new SolidColorBrush(rare)); var v = new Canvas { Width = W, Height = H, SnapsToDevicePixels = false };
            Put(v, new Border { CornerRadius = new CornerRadius(15), Background = _body, BorderBrush = Freeze(new SolidColorBrush(Mix(rare, Color.FromRgb(20, 17, 26), .45))), BorderThickness = new Thickness(2) }, 0, 0, W, H);
            var win = Window(c.type, 13, c.type == "Power" ? 34 : 40, W - 26, c.type == "Power" ? 162 : 156);
            var pic = _g.Picture(c.img, picture); var hole = new Path { Data = win, Stroke = edge, StrokeThickness = 3, Fill = pic == null ? _orb : Freeze(new ImageBrush(pic) { Stretch = Stretch.UniformToFill }) }; v.Children.Add(hole);
            // text panel
            Put(v, new Border { CornerRadius = new CornerRadius(8), Background = Freeze(new SolidColorBrush(Color.FromArgb(120, 9, 7, 13))) }, 13, 212, W - 26, H - 225);
            var text = Rich(up ? c.text_up : c.text, 17, up ? c.text : null); text.TextAlignment = TextAlignment.Center; text.Width = W - 46; text.LineHeight = 23;
            Put(v, new Viewbox { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, Child = text, VerticalAlignment = VerticalAlignment.Center }, 21, 218, W - 42, H - 237);
            // name
            var ribbon = Geometry.Parse($"M-5,10 H{W + 5} L{W - 3},27 L{W + 5},44 H-5 L3,27 Z"); ribbon.Freeze();
            v.Children.Add(new Path { Data = ribbon, Fill = Freeze(new LinearGradientBrush(Mix(rare, Colors.Black, .18), Mix(rare, Colors.Black, .5), 90)), Stroke = Dark, StrokeThickness = 1.5 });
            var name = new TextBlock { Text = c.name.TrimEnd('+') + (up ? "+" : ""), FontSize = 18, FontWeight = FontWeights.Bold, Foreground = up ? GreenB : Brushes.White, TextWrapping = TextWrapping.NoWrap, Effect = Shade };
            Put(v, new Viewbox { StretchDirection = StretchDirection.DownOnly, Child = name }, 36, 12, W - 66, 30);
            // type
            var plate = new Border { CornerRadius = new CornerRadius(9), Background = edge, HorizontalAlignment = HorizontalAlignment.Center, Padding = new Thickness(11, 1, 11, 2), Child = new TextBlock { Text = Words.Type(c.type) + (c.mp ? " · мережева гра" : ""), FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Dark } };
            Put(v, new Grid { Children = { plate } }, 0, 193, W);
            // costs
            if (c.cost != "" && _energy != null) Put(v, new Grid { Children = { new Image { Source = _energy }, Number(up ? c.cost_up : c.cost, up && Less(c.cost_up, c.cost), 25) } }, -19, -17, 61, 61);
            else if (c.cost != "") Put(v, new Grid { Children = { new Ellipse { Fill = _orb, Stroke = Dark, StrokeThickness = 2.5 }, new Ellipse { Margin = new Thickness(3), Stroke = Freeze(new SolidColorBrush(Color.FromArgb(110, 255, 255, 255))), StrokeThickness = 1 }, Number(up ? c.cost_up : c.cost, up && Less(c.cost_up, c.cost), 24) } }, -13, -11, 49, 49);
            var star = up ? c.star_up : c.star;
            double y = SpotY; bool blood = (_g.Data.id ?? "").ToLowerInvariant() == "upyr";
            if (star != "") Badge(v, blood ? new Image { Source = Icon("blood") } : _star != null ? new Image { Source = _star } : Star(40), blood ? 58 : 43, blood ? 58 : 43, .5, .5, blood ? 7 : 0, star, up && Less(c.star_up, c.star), "", ref y); // the drop is widest below its middle
            Price(v, "chains", "Ланцюги", c.chains, c.chains_up, up, ref y);
            Price(v, "steam", "Тиск", c.steam, c.steam_up, up, ref y);
            Price(v, "ammo", "Набої", c.ammo, c.ammo_up, up, ref y);
            return v;
        }
        static bool Less(string a, string b) { int x, y; return int.TryParse(a, out x) && int.TryParse(b, out y) && x < y; }
    }
}
