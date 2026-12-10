using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Media3D;
using System.Windows.Threading;
using KuryUI.Core;
using KuryUI.Native;
using KuryUI.Shell;
using KuryUI.Themes;
using Forms = System.Windows.Forms;

namespace KuryUI.StageManager;

/// <summary>
/// The left-edge floating 3D window strip (used by Stage Manager and Left-Edge Quick Switcher):
/// rounded, 3D-tilted live window cards with a squircle app icon badge on the bottom-left corner,
/// floating over the desktop with no opaque background panel.
/// </summary>
public sealed class StageStripWindow : OverlayWindow
{
    public const double StripWidth = 196;
    private const double CardW = 154, CardH = 112, TiltDeg = 24;

    private readonly IWindowStripSource _source;
    private readonly Grid _root = new() { Background = Brushes.Transparent };
    private readonly StackPanel _list = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 0, 0) };
    private readonly TranslateTransform _slide = new();
    private readonly DispatcherTimer _tick = new() { Interval = TimeSpan.FromMilliseconds(50) };
    private readonly DispatcherTimer _idleClear = new() { Interval = TimeSpan.FromSeconds(15) };

    private static readonly SolidColorBrush DarkBadgeBg = Freeze(Color.FromArgb(0xC8, 0x26, 0x28, 0x32));
    private static readonly SolidColorBrush LightBadgeBg = Freeze(Color.FromArgb(0xDC, 0xFF, 0xFF, 0xFF));
    private static readonly SolidColorBrush BadgeBorder = Freeze(Color.FromArgb(0x80, 0xFF, 0xFF, 0xFF));
    private static readonly SolidColorBrush CloseHoverBg = Freeze(Color.FromRgb(0xE0, 0x44, 0x3A));
    private static readonly SolidColorBrush CloseNormalBg = Freeze(Color.FromArgb(0xB8, 0x22, 0x22, 0x26));
    private static readonly SolidColorBrush CloseBorder = Freeze(Color.FromArgb(0x60, 0xFF, 0xFF, 0xFF));
    private static readonly SolidColorBrush PlaceholderBg = Freeze(Color.FromArgb(0xB8, 0x2A, 0x2A, 0x32));
    private static readonly SolidColorBrush PlaceholderBorder = Freeze(Color.FromArgb(0x52, 0xFF, 0xFF, 0xFF));

    private static SolidColorBrush Freeze(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }

    private Forms.Screen _screen = Forms.Screen.PrimaryScreen;
    private bool _shown;            // currently visible (auto or revealed)
    private bool _revealedByEdge;   // shown because the pointer hit the left edge
    private bool _dirty = true;
    private DateTime _atEdgeSince = DateTime.MaxValue, _awaySince = DateTime.MaxValue;
    private DateTime _lastSnapshots = DateTime.MinValue;
    private bool _hasCards;
    private int _tickCount;
    private bool _suspendedForGame;
    private int _scrollOffset;

    public StageStripWindow(IWindowStripSource source) : base(SurfaceKind.Transparent, noActivate: true)
    {
        _source = source;
        Title = "KuryUI Stage Manager";
        Width = StripWidth;
        _list.RenderTransform = _slide;
        _root.Children.Add(_list);
        Content = _root;
        PreviewMouseWheel += OnWheel;
        Loaded += OnLoaded;
        _idleClear.Tick += (_, _) =>
        {
            _idleClear.Stop();
            if (!_shown && !_source.AutoShowWhenFree)
            {
                WindowSnapshots.Clear();
                MemoryTrimmer.TrimSoon(400);
            }
        };
        Closed += (_, _) =>
        {
            _tick.Stop();
            _idleClear.Stop();
            _source.StripChanged -= OnStripChanged;
            ClearCards();
        };
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        Place();
        _list.Opacity = 0;
        _slide.X = -StripWidth;
        _root.IsHitTestVisible = false;
        _source.StripChanged += OnStripChanged;
        _tick.Tick += (_, _) => Tick();
        _tick.Start();
        _hasCards = _source.GetStripWindows(_screen).Count > 0;
    }

    private void Place()
    {
        var wa = _screen.WorkingArea;
        double s = Win32.GetScaleForScreen(_screen);
        PlacePx(_screen.Bounds.Left, wa.Top, (int)Math.Ceiling(StripWidth * s), wa.Height);
    }

    private void OnStripChanged() => Dispatcher.BeginInvoke(() =>
    {
        _scrollOffset = 0;
        if (!_shown)
        {
            _dirty = true;
            _hasCards = _source.GetStripWindows(_screen).Count > 0;
            return;
        }
        RefreshSnapshots(force: false);
        Place();
        Rebuild();
    });

    private void OnWheel(object sender, MouseWheelEventArgs e)
    {
        if (!_shown) return;
        _scrollOffset = Math.Max(0, _scrollOffset + (e.Delta < 0 ? 1 : -1));
        Rebuild();
        e.Handled = true;
    }

    /// <summary>
    /// In Quick Switcher mode, triggers on any monitor whose left edge is an outer edge (no display adjacent to its left).
    /// In Stage Manager mode, stays on PrimaryScreen.
    /// </summary>
    private Forms.Screen EdgeScreenFor(Win32.POINT p)
    {
        if (_source.AutoShowWhenFree) return Forms.Screen.PrimaryScreen;
        var cur = Forms.Screen.FromPoint(new System.Drawing.Point(p.X, p.Y));
        bool hasLeftNeighbor = Forms.Screen.AllScreens.Any(other =>
            other.DeviceName != cur.DeviceName &&
            other.Bounds.Right == cur.Bounds.Left &&
            p.Y >= other.Bounds.Top && p.Y < other.Bounds.Bottom);
        return hasLeftNeighbor ? null : cur;
    }

    // ===================== visibility =====================
    private void Tick()
    {
        // No window of ours over a game, even a see-through one.
        bool game = GameDetector.IsGameInFront();
        if (game != _suspendedForGame)
        {
            _suspendedForGame = game;
            if (game) SetShown(false);
        }
        if (_suspendedForGame) { _tickCount++; return; }

        if (++_tickCount % 8 == 0) _hasCards = _source.GetStripWindows(_screen).Count > 0;
        if (!_hasCards && !_source.AutoShowWhenFree)
        {
            // When hidden in Quick Switcher mode, still probe when pointer hits the outer left edge.
            Win32.GetCursorPos(out var probe);
            var candidate = EdgeScreenFor(probe);
            if (candidate != null && probe.X <= candidate.Bounds.Left + 2)
            {
                _screen = candidate;
                _hasCards = _source.GetStripWindows(_screen).Count > 0;
            }
        }
        if (!_hasCards) { SetShown(false); return; }

        Win32.GetCursorPos(out var p);
        var targetScreen = _revealedByEdge ? _screen : (EdgeScreenFor(p) ?? _screen);
        var b = targetScreen.Bounds;
        var wa = targetScreen.WorkingArea;
        double s = Win32.GetScaleForScreen(targetScreen);
        int stripRight = b.Left + (int)(StripWidth * s);

        // Auto: visible while the window on stage doesn't overlap the strip area (Stage Manager only).
        bool free = false;
        if (_source.AutoShowWhenFree)
        {
            free = true;
            var fg = WindowTracker.Instance.ForegroundWindow;
            if (fg != IntPtr.Zero && Win32.IsWindow(fg) && !Win32.IsIconic(fg) && Win32.IsOnMonitor(fg, targetScreen))
            {
                var f = Win32.GetFrameBounds(fg);
                free = f.Left >= stripRight || f.Bottom <= wa.Top || f.Top >= wa.Bottom;
            }
        }

        // Edge reveal: push the pointer against the left edge.
        bool buttons = Forms.Control.MouseButtons != Forms.MouseButtons.None;
        if (!_revealedByEdge)
        {
            bool allowEdge = EdgeScreenFor(p) != null;
            bool atEdge = allowEdge && !buttons && p.X <= b.Left + 2 && p.Y > wa.Top && p.Y < wa.Bottom;
            if (atEdge)
            {
                if (_atEdgeSince == DateTime.MaxValue) _atEdgeSince = DateTime.Now;
                int dwellMs = _source.AutoShowWhenFree ? 120 : 85;
                if ((DateTime.Now - _atEdgeSince).TotalMilliseconds >= dwellMs && !FullScreenGuard.IsFullScreenAppActive())
                {
                    _screen = targetScreen;
                    _revealedByEdge = true;
                    _awaySince = DateTime.MaxValue;
                }
            }
            else _atEdgeSince = DateTime.MaxValue;
        }
        else
        {
            bool away = p.X > stripRight + (int)(24 * s) || p.Y < wa.Top || p.Y > wa.Bottom;
            if (away)
            {
                if (_awaySince == DateTime.MaxValue) _awaySince = DateTime.Now;
                int awayMs = _source.AutoShowWhenFree ? 350 : 250;
                if ((DateTime.Now - _awaySince).TotalMilliseconds >= awayMs)
                {
                    _revealedByEdge = false;
                    _atEdgeSince = DateTime.MaxValue;
                }
            }
            else _awaySince = DateTime.MaxValue;
        }

        SetShown(free || _revealedByEdge);
    }

    private void SetShown(bool show)
    {
        if (show == _shown) return;
        _shown = show;
        if (show)
        {
            _idleClear.Stop();
            _scrollOffset = 0;
            RefreshSnapshots(force: true);
            if (_dirty || _cards.Count == 0) Rebuild();
            Place();
        }
        _root.IsHitTestVisible = show;
        var ease = new CubicEase { EasingMode = show ? EasingMode.EaseOut : EasingMode.EaseIn };
        var dur = TimeSpan.FromMilliseconds(show ? 240 : 170);
        var slideAnim = new DoubleAnimation(show ? 0 : -StripWidth, dur) { EasingFunction = ease };
        if (!show)
        {
            slideAnim.Completed += (_, _) =>
            {
                if (_shown) return;
                ClearCards();
                _dirty = true;
                if (!_source.AutoShowWhenFree)
                {
                    _idleClear.Stop();
                    _idleClear.Start();
                }
            };
        }
        _slide.BeginAnimation(TranslateTransform.XProperty, slideAnim);
        _list.BeginAnimation(OpacityProperty, new DoubleAnimation(show ? 1 : 0, dur) { EasingFunction = ease });
    }

    private void ClearCards()
    {
        foreach (var card in _cards.Values)
        {
            card.Snap = null;
            card.Face.Children.Clear();
        }
        _cards.Clear();
        _list.Children.Clear();
    }

    public void Conceal()
    {
        _revealedByEdge = false;
        _atEdgeSince = DateTime.MaxValue;
        SetShown(false);
    }

    /// <summary>Visible strip windows still have live content: capture fresh images.</summary>
    private void RefreshSnapshots(bool force)
    {
        double minSeconds = _source.AutoShowWhenFree ? 3.0 : 1.5;
        if (!force && (DateTime.Now - _lastSnapshots).TotalSeconds < minSeconds) return;
        _lastSnapshots = DateTime.Now;
        foreach (var (_, w) in _source.GetStripWindows(_screen))
            if (!Win32.IsIconic(w.Hwnd)) _source.TakeSnapshot(w.Hwnd);
    }

    // ===================== cards =====================
    private sealed class Card
    {
        public IntPtr Hwnd;
        public RunningApp App;
        public AppWindow Window;
        public Grid Root;
        public readonly Grid Face = new();
        public Border BadgeFrame;
        public Image Badge;
        public Border CloseButton;
        public ImageSource Snap;
        public string IconSource;
        public AxisAngleRotation3D Rotation;
        public readonly ScaleTransform Scale = new(1, 1);
        public readonly TranslateTransform Move = new();
    }

    private readonly Dictionary<IntPtr, Card> _cards = new();

    private void Rebuild()
    {
        _dirty = false;
        double dpi = Win32.GetScaleForScreen(_screen);
        int cap = Math.Max(3, (int)((_screen.WorkingArea.Height / dpi - 40) / (CardH + 14)));
        var all = _source.GetStripWindows(_screen);
        _hasCards = all.Count > 0;
        _scrollOffset = Math.Clamp(_scrollOffset, 0, Math.Max(0, all.Count - cap));
        var desired = all.Skip(_scrollOffset).Take(cap).ToList();
        var keep = desired.Select(d => d.Window.Hwnd).ToHashSet();

        var before = new Dictionary<IntPtr, double>();
        foreach (var kv in _cards)
            if (_list.Children.Contains(kv.Value.Root)) before[kv.Key] = VisualTreeHelper.GetOffset(kv.Value.Root).Y;

        foreach (var gone in _cards.Keys.Where(k => !keep.Contains(k)).ToList())
        {
            _list.Children.Remove(_cards[gone].Root);
            _cards.Remove(gone);
        }

        var added = new List<Card>();
        int index = 0;
        foreach (var (app, w) in desired)
        {
            if (!_cards.TryGetValue(w.Hwnd, out var card))
            {
                card = MakeCard(w.Hwnd);
                _cards[w.Hwnd] = card;
                added.Add(card);
            }
            card.App = app;
            card.Window = w;
            UpdateCard(card);
            if (index >= _list.Children.Count || _list.Children[index] != card.Root)
            {
                _list.Children.Remove(card.Root);
                _list.Children.Insert(Math.Min(index, _list.Children.Count), card.Root);
            }
            index++;
        }

        if (!_shown) return;
        _list.UpdateLayout();

        int n = 0;
        foreach (var card in added)
        {
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            var delay = TimeSpan.FromMilliseconds(n++ * 35);
            card.Move.BeginAnimation(TranslateTransform.XProperty,
                new DoubleAnimation(-(CardW + 40), 0, TimeSpan.FromMilliseconds(280)) { EasingFunction = ease, BeginTime = delay });
            card.Root.BeginAnimation(OpacityProperty,
                new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)) { EasingFunction = ease, BeginTime = delay });
        }
        foreach (var kv in before)
        {
            if (!_cards.TryGetValue(kv.Key, out var card) || added.Contains(card)) continue;
            double dy = kv.Value - VisualTreeHelper.GetOffset(card.Root).Y;
            if (Math.Abs(dy) > 1)
                card.Move.BeginAnimation(TranslateTransform.YProperty,
                    new DoubleAnimation(dy, 0, TimeSpan.FromMilliseconds(260)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        }
    }

    private Card MakeCard(IntPtr hwnd)
    {
        var card = new Card { Hwnd = hwnd };
        var root = new Grid { Width = CardW, Height = CardH, Margin = new Thickness(0, 4, 0, 10), Cursor = Cursors.Hand, Background = Brushes.Transparent };
        card.Root = root;
        root.Children.Add(card.Face);

        // App icon squircle badge overlapping the bottom-left corner (macOS Stage Manager style).
        var badge = new Image { Width = 24, Height = 24, Stretch = Stretch.Uniform };
        RenderOptions.SetBitmapScalingMode(badge, BitmapScalingMode.HighQuality);
        var badgeFrame = new Border
        {
            Width = 32, Height = 32, CornerRadius = new CornerRadius(8),
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(-2, 0, 0, 4), Padding = new Thickness(3),
            Background = LightBadgeBg,
            BorderBrush = BadgeBorder,
            BorderThickness = new Thickness(0.8),
            Child = badge,
            Effect = new DropShadowEffect { BlurRadius = 8, ShadowDepth = 2, Opacity = 0.45 },
        };
        card.BadgeFrame = badgeFrame;
        card.Badge = badge;
        root.Children.Add(badgeFrame);

        // Close button on top-right when hovered
        var closeText = new TextBlock
        {
            Text = "✕", FontSize = 9.5, Foreground = Brushes.White,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };
        var closeBtn = new Border
        {
            Width = 20, Height = 20, CornerRadius = new CornerRadius(10),
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 4, 8, 0),
            Background = CloseNormalBg,
            BorderBrush = CloseBorder,
            BorderThickness = new Thickness(0.8),
            Child = closeText,
            Visibility = Visibility.Collapsed,
            Cursor = Cursors.Hand,
        };
        closeBtn.MouseEnter += (_, _) => closeBtn.Background = CloseHoverBg;
        closeBtn.MouseLeave += (_, _) => closeBtn.Background = CloseNormalBg;
        closeBtn.MouseLeftButtonDown += (_, e) => e.Handled = true;
        closeBtn.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            WindowTracker.Close(hwnd);
        };
        card.CloseButton = closeBtn;
        root.Children.Add(closeBtn);

        root.RenderTransform = new TransformGroup { Children = { card.Scale, card.Move } };
        root.RenderTransformOrigin = new Point(0.35, 0.5);

        void ScaleTo(double v, int ms)
        {
            var d = TimeSpan.FromMilliseconds(ms);
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            card.Scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(v, d) { EasingFunction = ease });
            card.Scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(v, d) { EasingFunction = ease });
        }

        root.MouseEnter += (_, _) =>
        {
            card.Rotation?.BeginAnimation(AxisAngleRotation3D.AngleProperty, new DoubleAnimation(TiltDeg * 0.25, TimeSpan.FromMilliseconds(180)));
            ScaleTo(1.07, 180);
            closeBtn.Visibility = Visibility.Visible;
        };
        root.MouseLeave += (_, _) =>
        {
            card.Rotation?.BeginAnimation(AxisAngleRotation3D.AngleProperty, new DoubleAnimation(TiltDeg, TimeSpan.FromMilliseconds(220)));
            ScaleTo(1, 220);
            closeBtn.Visibility = Visibility.Collapsed;
        };
        root.MouseLeftButtonDown += (_, _) => ScaleTo(0.97, 90);
        root.MouseLeftButtonUp += (_, _) =>
        {
            ScaleTo(1.07, 120);
            Conceal();
            if (card.App != null && card.Window != null) _source.Bring(card.App, card.Window);
        };
        return card;
    }

    /// <summary>Refreshes a card's preview, icon and tooltip without recreating it.</summary>
    private void UpdateCard(Card card)
    {
        var top = card.Window;
        var snap = _source.Snapshot(top.Hwnd);
        if (snap == null && !Win32.IsIconic(top.Hwnd))
        {
            _source.TakeSnapshot(top.Hwnd);
            snap = _source.Snapshot(top.Hwnd);
        }

        string icon = card.App.IconSource;
        if (icon != card.IconSource)
        {
            card.IconSource = icon;
            LoadIcon(card.Badge, icon);
        }

        if (card.BadgeFrame != null)
        {
            card.BadgeFrame.Background = ThemeManager.IsDark ? DarkBadgeBg : LightBadgeBg;
        }

        if (!ReferenceEquals(snap, card.Snap) || card.Face.Children.Count == 0)
        {
            card.Snap = snap;
            card.Face.Children.Clear();
            card.Rotation = null;
            if (snap != null)
            {
                card.Face.Children.Add(Tilted(snap, CardW, CardH, out var rotation));
                card.Rotation = rotation;
                if (card.Root.IsMouseOver) rotation.Angle = TiltDeg * 0.25;
            }
            else
            {
                var placeholder = new Border
                {
                    Width = CardW * 0.78, Height = CardH * 0.62, CornerRadius = new CornerRadius(10),
                    Background = PlaceholderBg,
                    BorderBrush = PlaceholderBorder, BorderThickness = new Thickness(0.8),
                    Effect = new DropShadowEffect { BlurRadius = 14, ShadowDepth = 3, Opacity = 0.45 },
                    RenderTransform = new SkewTransform(0, -8), RenderTransformOrigin = new Point(0.5, 0.5),
                };
                var bigIcon = new Image { Width = 38, Height = 38 };
                placeholder.Child = bigIcon;
                LoadIcon(bigIcon, icon);
                card.Face.Children.Add(placeholder);
            }
        }

        card.Root.ToolTip = string.IsNullOrWhiteSpace(top.Title) ? card.App.Name : $"{card.App.Name} \u2014 {top.Title}";
    }

    /// <summary>A rounded window image on a 3D quad, turned around the vertical axis like macOS Stage Manager.</summary>
    private static FrameworkElement Tilted(ImageSource img, double w, double h, out AxisAngleRotation3D rotation)
    {
        double aspect = img.Width / Math.Max(1, img.Height);
        double a = Math.Clamp(aspect, 0.6, 2.4);
        var mesh = new MeshGeometry3D
        {
            Positions = new Point3DCollection { new(-a, -1, 0), new(a, -1, 0), new(a, 1, 0), new(-a, 1, 0) },
            TriangleIndices = new Int32Collection { 0, 1, 2, 0, 2, 3 },
            TextureCoordinates = new PointCollection { new(0, 1), new(1, 1), new(1, 0), new(0, 0) },
        };
        var brush = new ImageBrush(img) { Stretch = Stretch.Fill };
        brush.Freeze();
        var model = new GeometryModel3D(mesh, new DiffuseMaterial(brush)) { BackMaterial = new DiffuseMaterial(brush) };
        rotation = new AxisAngleRotation3D(new Vector3D(0, 1, 0), TiltDeg);
        model.Transform = new RotateTransform3D(rotation);

        var group = new Model3DGroup();
        group.Children.Add(new AmbientLight(Colors.White));
        group.Children.Add(model);

        double distance = Math.Max(2.2 * a / 0.83, 2.2 / (0.83 * h / w));
        var viewport = new Viewport3D
        {
            Width = w, Height = h, IsHitTestVisible = false, ClipToBounds = false,
            Camera = new PerspectiveCamera(new Point3D(0, 0, distance), new Vector3D(0, 0, -1), new Vector3D(0, 1, 0), 45),
            Effect = new DropShadowEffect { BlurRadius = 16, ShadowDepth = 4, Opacity = 0.5 },
        };
        viewport.Children.Add(new ModelVisual3D { Content = group });
        return viewport;
    }

    private static void LoadIcon(Image target, string source)
    {
        int px = ShellIcons.PixelsFor(24);
        var cached = ShellIcons.TryGetCached(source, px) ?? ShellIcons.TryGetCached(source, 128);
        if (cached != null) { target.Source = cached; return; }
        ShellIcons.LoadInto(target, source, px);
    }
}
