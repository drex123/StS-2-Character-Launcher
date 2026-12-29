using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace Sts2Launcher
{
    public static class Anim
    {
        static readonly IEasingFunction Out = Freeze(new CubicEase { EasingMode = EasingMode.EaseOut });
        static IEasingFunction Freeze(EasingFunctionBase e) { e.Freeze(); return e; }
        /// <summary>Follows the Windows setting "Animation effects".</summary>
        public static bool On => SystemParameters.ClientAreaAnimation;
        public static void To(this IAnimatable o, DependencyProperty p, double to, int ms = 220, double? from = null, int delay = 0, Action then = null)
        {
            if (!On) { ms = 1; delay = 0; }
            var a = new DoubleAnimation(to, TimeSpan.FromMilliseconds(ms)) { EasingFunction = Out, BeginTime = TimeSpan.FromMilliseconds(delay) };
            if (from != null) { a.From = from; if (delay > 0) ((DependencyObject)o).SetValue(p, from.Value); }
            if (then != null) a.Completed += (s, e) => then();
            o.BeginAnimation(p, a);
        }
        static TranslateTransform Shift(UIElement e) { var t = e.RenderTransform as TranslateTransform; if (t == null || t.IsFrozen) e.RenderTransform = t = new TranslateTransform(); return t; }
        public static T Rise<T>(this T e, int delay = 0, double dy = 14, int ms = 320) where T : UIElement { e.To(UIElement.OpacityProperty, 1, ms, 0, delay); Shift(e).To(TranslateTransform.YProperty, 0, ms, dy, delay); return e; }
        public static void SlideIn(this UIElement e, double dx) { e.To(UIElement.OpacityProperty, 1, 260, 0); Shift(e).To(TranslateTransform.XProperty, 0, 320, dx); }
        /// <summary>Unlike Click this also hears screen readers and other helpers.</summary>
        public static void Turned(this System.Windows.Controls.Primitives.ToggleButton b, Action a) { b.Checked += (s, e) => a(); b.Unchecked += (s, e) => a(); }
        /// <summary>A whole click: pressed and released here. A release alone may belong to a click that began on something else.</summary>
        public static void Clicked(this UIElement e, Action a) { bool down = false; e.MouseLeftButtonDown += (s, x) => down = true; e.MouseLeave += (s, x) => down = false; e.MouseLeftButtonUp += (s, x) => { if (down) { down = false; a(); } }; }
        /// <summary>Grows a little under the pointer.</summary>
        public static void Grow(this FrameworkElement e, FrameworkElement what, double k)
        {
            var s = new ScaleTransform(1, 1); what.RenderTransform = s; what.RenderTransformOrigin = new Point(.5, .5);
            e.MouseEnter += (a, b) => { s.To(ScaleTransform.ScaleXProperty, k, 200); s.To(ScaleTransform.ScaleYProperty, k, 200); };
            e.MouseLeave += (a, b) => { s.To(ScaleTransform.ScaleXProperty, 1, 260); s.To(ScaleTransform.ScaleYProperty, 1, 260); };
        }

        /// <summary>The wheel glides instead of jumping.</summary>
        public static void Glide(ScrollViewer v)
        {
            double goal = 0; bool run = false; TimeSpan last = TimeSpan.Zero; EventHandler tick = null;
            tick = (s, e) =>
            {
                var now = ((RenderingEventArgs)e).RenderingTime; if (now == last) return; double dt = last == TimeSpan.Zero ? .016 : Math.Min(.05, (now - last).TotalSeconds); last = now;
                double gap = goal - v.VerticalOffset; if (Math.Abs(gap) < .6 || !v.IsVisible) { v.ScrollToVerticalOffset(goal); CompositionTarget.Rendering -= tick; run = false; return; }
                v.ScrollToVerticalOffset(v.VerticalOffset + gap * (1 - Math.Exp(-dt * 16)));
            };
            v.PreviewMouseWheel += (s, e) =>
            {
                if (!On || e.OriginalSource is DependencyObject d && Inner(d, v)) return;
                if (!run) goal = v.VerticalOffset; goal = Math.Max(0, Math.Min(v.ScrollableHeight, goal - e.Delta * .9)); e.Handled = true;
                if (!run) { run = true; last = TimeSpan.Zero; CompositionTarget.Rendering += tick; }
            };
        }
        // a text box with its own scrolling keeps its wheel
        static bool Inner(DependencyObject d, ScrollViewer v)
        {
            for (; d != null && d != v; d = d is Visual ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d)) if (d is ScrollViewer s && s.ScrollableHeight > 0) return true;
            return false;
        }
    }

    /// <summary>A scaled card. Rounding to pixels may leave it a hair less room than it asked for, and WPF would then cut off the price badges and the ribbon that stand out over its edge.</summary>
    public class CardBox : Viewbox { protected override Geometry GetLayoutClip(Size room) => null; }

    /// <summary>A grid of equal tiles. When the order or the filter changes, the tiles travel to their new places.</summary>
    public class FlowPanel : Panel
    {
        public double ItemW = 200, ItemH = 280, Gap = 18; public bool Stretch;
        List<UIElement> _shown = new List<UIElement>(); readonly Dictionary<UIElement, KeyValuePair<int, Point>> _at = new Dictionary<UIElement, KeyValuePair<int, Point>>(); int _cols; double _w;
        public void Show(IEnumerable<UIElement> list)
        {
            _shown = list.ToList(); var set = new HashSet<UIElement>(_shown);
            foreach (UIElement c in Children) c.Visibility = set.Contains(c) ? Visibility.Visible : Visibility.Collapsed;
            foreach (var c in _at.Keys.Where(k => !set.Contains(k)).ToList()) _at.Remove(c);
            InvalidateMeasure(); InvalidateArrange();
        }
        protected override Size MeasureOverride(Size a)
        {
            double w = double.IsInfinity(a.Width) ? 900 : a.Width; _cols = Math.Max(1, (int)((w + Gap) / (ItemW + Gap))); _w = Stretch ? Math.Min(ItemW * 1.45, (w - Gap * (_cols - 1)) / _cols) : ItemW;
            foreach (var c in _shown) c.Measure(new Size(_w, ItemH));
            int rows = (_shown.Count + _cols - 1) / _cols; return new Size(w, Math.Max(0, rows * (ItemH + Gap) - Gap));
        }
        protected override Size ArrangeOverride(Size f)
        {
            double left = Stretch ? 0 : Math.Max(0, (f.Width - _cols * _w - (_cols - 1) * Gap) / 2); int fresh = 0;
            for (int i = 0; i < _shown.Count; i++)
            {
                var c = _shown[i]; int cell = i / _cols * 1000 + i % _cols; var p = new Point(left + i % _cols * (_w + Gap), i / _cols * (ItemH + Gap)); c.Arrange(new Rect(p, new Size(_w, ItemH)));
                KeyValuePair<int, Point> was; bool had = _at.TryGetValue(c, out was); _at[c] = new KeyValuePair<int, Point>(cell, p); if (had && was.Key == cell) continue;
                if (!had) { c.Rise(Math.Min(260, 14 * fresh++), 22, 300); continue; }
                var t = c.RenderTransform as TranslateTransform ?? new TranslateTransform(); c.RenderTransform = t;
                t.To(TranslateTransform.XProperty, 0, 420, was.Value.X + t.X - p.X); t.To(TranslateTransform.YProperty, 0, 420, was.Value.Y + t.Y - p.Y);
            }
            return f;
        }
    }

    /// <summary>Plays the frames of an animation. The hero stands on the ground line of the element.</summary>
    public class Stage : FrameworkElement
    {
        BitmapSource[] _f; GClip _c; bool _loop; Action _then; TimeSpan _start; bool _fresh; int _i; bool _run;
        /// <summary>The largest space a standing form needs, in pixels of the frames.</summary>
        public double NeedUp = 420, NeedSide = 300;
        public Stage() { RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality); IsVisibleChanged += (s, e) => Turn(IsVisible && _f != null); Unloaded += (s, e) => Turn(false); Loaded += (s, e) => Turn(_f != null); }
        void Turn(bool on) { if (on == _run) return; _run = on; if (on) { _fresh = true; CompositionTarget.Rendering += Tick; } else CompositionTarget.Rendering -= Tick; }
        public void Play(BitmapSource[] frames, GClip c, bool loop, Action then = null) { _f = frames; _c = c; _loop = loop; _then = then; _i = 0; _fresh = true; Turn(IsVisible); InvalidateVisual(); }
        void Tick(object s, EventArgs e)
        {
            var now = ((RenderingEventArgs)e).RenderingTime; if (_fresh) { _start = now; _fresh = false; } int i = (int)((now - _start).TotalSeconds * _c.fps);
            if (i >= _f.Length) { if (_loop) i %= _f.Length; else { i = _f.Length - 1; if (_then != null) { var t = _then; _then = null; t(); return; } } }
            if (i != _i) { _i = i; InvalidateVisual(); }
        }
        protected override void OnRender(DrawingContext d)
        {
            d.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize)); if (_f == null || _i >= _f.Length) return;
            double k = Math.Min(ActualHeight * .84 / NeedUp, ActualWidth * .47 / NeedSide), x = ActualWidth / 2, y = ActualHeight * .9; d.DrawImage(_f[_i], new Rect(x - _c.x * k, y - _c.y * k, _c.w * k, _c.h * k));
        }
    }
}
