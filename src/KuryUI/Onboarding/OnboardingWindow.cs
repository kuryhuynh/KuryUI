using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using KuryUI.Core;
using KuryUI.Native;
using KuryUI.Shell;
using KuryUI.Themes;
using Forms = System.Windows.Forms;

namespace KuryUI.Onboarding;

/// <summary>
/// The welcome tour shown the first time KuryUI starts: a frosted-glass window (the same look as Settings and About This PC),
/// a handful of short pages and a quick "make it yours" step (appearance, accent color, three switches).
/// Everything applies live; the close button, Esc or Get Started all mark the tour as done. Reopen it from the Pear menu.
/// </summary>
public sealed class OnboardingWindow : OverlayWindow
{
    private const double WindowW = 880, WindowH = 660;

    private readonly List<Func<UIElement>> _pages = new();
    private readonly ContentPresenter _host = new();
    private readonly Border _card = new();
    private readonly StackPanel _dots = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    private readonly Button _back, _next;
    private readonly ScaleTransform _cardScale = new(0.94, 0.94);
    private int _index = -1;
    private bool _finishing;
    private TextBlock _hint;
    private readonly string _startLanguage = Loc.Current;
    private readonly StackPanel _center = new() { VerticalAlignment = VerticalAlignment.Center };


    private static AppSettings S => SettingsStore.Current;

    /// <summary>Frosted glass that stays readable in the light theme.</summary>
    protected override Color GlassTint => ThemeManager.ReadableGlassTint;

    public OnboardingWindow() : base(SurfaceKind.Popup, noActivate: false)
    {
        Title = L.Pick("KuryUI Welcome", "Chào mừng đến với KuryUI");
        FallbackCornerRadius = 12;

        _back = FlatButton(L.Pick("Back", "Quay lại"), () => Step(-1));
        _next = AccentButton(L.Pick("Continue", "Tiếp tục"), () => { if (_index == _pages.Count - 1) Finish(); else Step(1); });

        BuildPages();
        Content = BuildShell();

        PreviewKeyDown += OnKey;
        ThemeManager.ThemeChanged += OnThemeChanged;
        L.LanguageChanged += OnLanguageChanged;
        Closed += (_, _) =>
        {
            ThemeManager.ThemeChanged -= OnThemeChanged;
            L.LanguageChanged -= OnLanguageChanged;
            _pages.Clear();
            _host.Content = null;
            Content = null;
            MemoryTrimmer.TrimSoon(600);
        };
    }

    // ===================== opening / closing =====================
    public void Open()
    {
        var screen = Forms.Screen.PrimaryScreen;
        double s = Win32.GetScaleForScreen(screen);
        var work = screen.WorkingArea;
        Width = Math.Min(WindowW, work.Width / s - 40);
        Height = Math.Min(WindowH, work.Height / s - 40);
        int w = (int)Math.Ceiling(Width * s), h = (int)Math.Ceiling(Height * s);

        Opacity = 0;
        Show();
        PlacePx(work.Left + (work.Width - w) / 2, work.Top + (work.Height - h) / 2, w, h);
        Activate();
        Win32.ActivateWindow(Handle);
        Focus();

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(380)) { EasingFunction = ease });
        Go(0, 0);
    }

    private void Finish()
    {
        if (_finishing) return;
        _finishing = true;
        S.OnboardingDone = true;
        SettingsStore.Save(raiseEvent: false);
        var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(240)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn } };
        // The menu bar, Dock and the rest were built in the language KuryUI started with: restart so they all use the new one.
        fade.Completed += (_, _) => { Close(); if (Loc.Current != _startLanguage) App.Instance.Restart(); };
        BeginAnimation(OpacityProperty, fade);
    }

    // ===================== shell =====================
    private UIElement BuildShell()
    {
        var root = new Grid { Background = Brushes.Transparent };

        // The window itself is the card (frosted glass), so the content fills it.
        _card.HorizontalAlignment = HorizontalAlignment.Stretch;
        _card.VerticalAlignment = VerticalAlignment.Stretch;
        _card.Background = Brushes.Transparent;

        var layout = new Grid { Margin = new Thickness(0, 0, 0, 0) };
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        layout.Children.Add(_host);

        // Close (finishes the tour), Windows style, in the corner
        var windowButtons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top };
        GlassChrome.AddCloseButton(windowButtons, Finish);
        layout.Children.Add(windowButtons);
        GlassChrome.EnableDrag(this, root);

        // Footer: Back | dots | Continue
        var footer = new Grid { Margin = new Thickness(28, 6, 28, 26) };
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
        footer.ColumnDefinitions.Add(new ColumnDefinition());
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(160) });
        _back.HorizontalAlignment = HorizontalAlignment.Left;
        _next.HorizontalAlignment = HorizontalAlignment.Right;
        _next.MinWidth = 130;
        _hint = new TextBlock { Text = L.Pick("\u2190 \u2192 to move", "\u2190 \u2192 để chuyển trang"), FontSize = 11, Opacity = 0.42, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 7, 0, 0) };
        _hint.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Text");
        _center.Children.Add(_dots);
        _center.Children.Add(_hint);
        Grid.SetColumn(_center, 1);
        Grid.SetColumn(_next, 2);
        footer.Children.Add(_back);
        footer.Children.Add(_center);
        footer.Children.Add(_next);
        Grid.SetRow(footer, 1);
        layout.Children.Add(footer);

        _card.Child = layout;
        root.Children.Add(_card);
        return root;
    }

    private static UIElement Glow(double size, double opacity, Point at, Func<Color> color)
    {
        var e = new Ellipse
        {
            Width = size, Height = size, Opacity = opacity, IsHitTestVisible = false,
            Fill = new SolidColorBrush(color()),
            Effect = new BlurEffect { Radius = 150, KernelType = KernelType.Gaussian },
        };
        // Position as a fraction of the window once it is laid out.
        e.Loaded += (_, _) =>
        {
            if (e.Parent is Canvas c && Window.GetWindow(e) is Window w)
            {
                Canvas.SetLeft(e, w.ActualWidth * at.X - size / 2);
                Canvas.SetTop(e, w.ActualHeight * at.Y - size / 2);
            }
        };
        return e;
    }

    private void OnThemeChanged() { }

    private string NextLabel(int index) =>
        index == _pages.Count - 1 ? L.Pick("Get Started", "Bắt đầu ngay")
        : index == 0 ? L.Pick("Let's go", "Khám phá")
        : L.Pick("Continue", "Tiếp tục");

    private void OnLanguageChanged() => Dispatcher.BeginInvoke(() =>
    {
        Title = L.Pick("KuryUI Welcome", "Chào mừng đến với KuryUI");
        _back.Content = L.Pick("Back", "Quay lại");
        if (_center.Children.OfType<TextBlock>().FirstOrDefault() is TextBlock hint)
            hint.Text = L.Pick("\u2190 \u2192 to move", "\u2190 \u2192 để chuyển trang");
        _pages.Clear();
        BuildPages();
        if (_index >= 0 && _index < _pages.Count)
        {
            _host.Content = _pages[_index]();
            _next.Content = NextLabel(_index);
        }
    });

    // ===================== navigation =====================
    private void Step(int delta)
    {
        int next = Math.Clamp(_index + delta, 0, _pages.Count - 1);
        if (next != _index) Go(next, delta);
    }

    private void Go(int index, int direction)
    {
        _index = index;
        var page = _pages[index]();
        Loc.TranslateTree(page);
        var move = new TranslateTransform(direction * 40, 0);
        page.RenderTransform = move;
        page.Opacity = 0;
        _host.Content = page;

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        page.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(260)));
        move.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(direction * 40, 0, TimeSpan.FromMilliseconds(360)) { EasingFunction = ease });

        if (page is Panel stack)
        {
            int i = 0;
            foreach (UIElement child in stack.Children)
            {
                var rise = new TranslateTransform(0, 16);
                child.RenderTransform = rise;
                child.Opacity = 0;
                var delay = TimeSpan.FromMilliseconds(90 + i++ * 65);
                child.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(320)) { BeginTime = delay, EasingFunction = ease });
                rise.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(16, 0, TimeSpan.FromMilliseconds(420)) { BeginTime = delay, EasingFunction = ease });
            }
        }

        bool last = index == _pages.Count - 1;
        _back.Visibility = index == 0 ? Visibility.Hidden : Visibility.Visible;
        _next.Content = NextLabel(index);
        BuildDots();
    }

    private void BuildDots()
    {
        _dots.Children.Clear();
        for (int i = 0; i < _pages.Count; i++)
        {
            bool active = i == _index;
            var dot = new Border
            {
                Width = active ? 22 : 7, Height = 7, CornerRadius = new CornerRadius(3.5), Margin = new Thickness(3.5, 0, 3.5, 0),
                Opacity = active ? 1 : 0.35,
            };
            if (active) dot.SetResourceReference(Border.BackgroundProperty, "Brush.Accent");
            else dot.SetResourceReference(Border.BackgroundProperty, "Brush.Text");
            _dots.Children.Add(dot);
        }
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Right: case Key.Enter: case Key.Space:
                if (_index == _pages.Count - 1 && e.Key != Key.Right) Finish(); else Step(1);
                e.Handled = true; break;
            case Key.Left: Step(-1); e.Handled = true; break;
            case Key.Escape: Finish(); e.Handled = true; break;
        }
    }

    // ===================== pages =====================
    private void BuildPages()
    {
        _pages.Add(LanguagePage);

        _pages.Add(() => Page(Hero("pear"),
            L.Pick("Welcome to KuryUI", "Chào mừng đến với KuryUI"),
            L.Pick(
                "The best of Mac, Linux and Windows on your Windows PC: a menu bar, Dock, search and Control Center from the Mac, " +
                "and shortcuts and a shell from Linux. KuryUI runs alongside File Explorer and never modifies system files. " +
                "Let's take a quick look around. It takes less than a minute.",
                "Kết hợp trải nghiệm tốt nhất từ Mac, Linux và Windows ngay trên PC của bạn: thanh menu, Dock, tìm kiếm và Trung tâm điều khiển kiểu Mac, " +
                "cùng hệ thống phím tắt và shell kiểu Linux. KuryUI chạy song song với File Explorer và không chỉnh sửa tệp hệ thống. " +
                "Hãy dạo một vòng làm quen nhanh nhé — chưa tới một phút đâu.")));

        _pages.Add(() => Page(Hero("dock"),
            L.Pick("Your menu bar and Dock", "Thanh Menu và Dock"),
            L.Pick(
                "The menu bar on top shows the active app, battery, Wi‑Fi, volume and the clock. " +
                "The Dock hides until you push your pointer to the bottom edge. Hover over it and the icons grow. " +
                "Right-click any icon for more.",
                "Thanh menu phía trên hiển thị ứng dụng đang mở, pin, Wi‑Fi, âm lượng và đồng hồ. " +
                "Dock tự ẩn cho đến khi bạn đưa chuột xuống cạnh dưới màn hình — di chuột qua để phóng to biểu tượng, " +
                "nhấp chuột phải để xem thêm tùy chọn."),
            Hint("", "Dock", L.Pick("Push the pointer to the bottom edge of the screen", "Đưa con trỏ chuột xuống cạnh dưới màn hình"))));

        _pages.Add(() => Page(Hero("search"),
            L.Pick("Find anything, fast", "Tìm mọi thứ siêu nhanh"),
            L.Pick(
                "Search apps, files, settings and even do quick math. Or see every app on one screen and organize them into folders.",
                "Tìm kiếm ứng dụng, tệp tin, cài đặt hay thậm chí tính nhẩm nhanh. Hoặc xem toàn bộ ứng dụng trên một màn hình và gom vào thư mục."),
            Shortcut(KeysOf(S.LauncherHotkey), L.Pick("Search", "Tìm kiếm")),
            Shortcut(new[] { "Win" }, L.Pick("All Apps", "Tất cả ứng dụng")),
            Shortcut(KeysOf(S.AllAppsHotkey), L.Pick("All Apps", "Tất cả ứng dụng"))));

        _pages.Add(() => Page(Hero("control"),
            L.Pick("Control Center", "Trung tâm điều khiển"),
            L.Pick(
                "Click the toggle icon in the menu bar for volume, brightness, dark mode and media. " +
                "Click Wi‑Fi or Bluetooth to turn them on or off, and right-click them to pick a network or device.",
                "Nhấp vào biểu tượng công tắc trên thanh menu để chỉnh âm lượng, độ sáng, chế độ tối và trình phát media. " +
                "Nhấp trái vào Wi‑Fi hoặc Bluetooth để bật/tắt, nhấp phải để chọn mạng hoặc thiết bị."),
            Hint("", L.Pick("Wi‑Fi and Bluetooth", "Wi‑Fi và Bluetooth"), L.Pick("Left-click turns on or off, right-click chooses", "Nhấp trái để bật/tắt, nhấp phải để chọn"))));

        _pages.Add(() => Page(Hero("stage"),
            L.Pick("Left-edge switcher and Stage Manager", "Chuyển cửa sổ cạnh trái & Stage Manager"),
            L.Pick(
                "Move your pointer to the left screen edge to preview and switch open windows quickly with 3D cards, or turn on Stage Manager in Control Center to keep one app focused. " +
                "In All Apps, swipe with two fingers to change page and drag one app onto another to make a folder.",
                "Đưa chuột vào cạnh trái màn hình để xem trước và chuyển nhanh giữa các cửa sổ bằng thẻ 3D, hoặc bật Stage Manager trong Trung tâm điều khiển để tập trung một ứng dụng. " +
                "Trong Tất cả ứng dụng, vuốt hai ngón để chuyển trang và kéo ứng dụng này vào ứng dụng khác để tạo thư mục."),
            Hint("", L.Pick("Hot corners", "Góc nóng màn hình"), L.Pick("Bottom-left: all windows. Bottom-right: show the desktop", "Dưới-trái: xem mọi cửa sổ. Dưới-phải: hiện màn hình nền"))));

        _pages.Add(() => Page(Hero("desktops"),
            L.Pick("Works like a Linux window manager", "Điều khiển như trình quản lý cửa sổ Linux"),
            L.Pick(
                "Like i3, Hyprland or GNOME: your windows live on numbered desktops, and you move between them and carry windows along " +
                "without touching the mouse. Every key is a shortcut you can change in Settings \u2192 Shortcuts.",
                "Tương tự i3, Hyprland hay GNOME: các cửa sổ nằm trên từng màn hình ảo đánh số để bạn chuyển qua lại hoặc mang cửa sổ theo " +
                "mà không cần chạm chuột. Mọi phím đều có thể đổi lại trong Cài đặt \u2192 Phím tắt."),
            Shortcut(new[] { "Win", "1 \u2026 0" }, L.Pick("Go to desktop 1\u201310", "Chuyển tới màn hình 1\u201310")),
            Shortcut(new[] { "Win", "Shift", "1 \u2026 0" }, L.Pick("Move the window to a desktop", "Di chuyển cửa sổ sang màn hình")),
            Shortcut(new[] { "Alt", "1 \u2026 0" }, L.Pick("Jump to window 1\u201310 on this desktop", "Nhảy tới cửa sổ 1\u201310 hiện tại")),
            Hint("\uE7C4", L.Pick("Dock order", "Thứ tự trên Dock"), L.Pick("Windows are numbered like the Dock: left to right, pinned apps first", "Các cửa sổ được đánh số theo Dock: trái sang phải, ứng dụng ghim trước"))));

        _pages.Add(() => Page(Hero("terminal"),
            L.Pick("A few extras", "Một vài tiện ích hay"),
            L.Pick(
                "A frosted Terminal that remembers your commands, a clipboard history you can search, " +
                "and previews of an app's windows when you hover its icon in the Dock.",
                "Terminal kính mờ tự ghi nhớ lịch sử lệnh, khay nhớ tạm có tìm kiếm nhanh " +
                "và xem trước cửa sổ khi di chuột lên biểu tượng ứng dụng trên Dock."),
            Shortcut(KeysOf(KeysFor("terminal", "Win+T")), "Terminal"),
            Shortcut(KeysOf(KeysFor("clipboard", "Win+Shift+V")), L.Pick("Clipboard history", "Lịch sử khay nhớ tạm")),
            Hint("\uE7C4", L.Pick("Window previews", "Xem trước cửa sổ"), L.Pick("Hover over a Dock icon to peek at its windows", "Di chuột lên biểu tượng Dock để xem nhanh các cửa sổ"))));

        _pages.Add(PersonalizePage);
        _pages.Add(WallpaperPage);

        _pages.Add(() => Page(Hero("check"),
            L.Pick("You're all set", "Mọi thứ đã sẵn sàng"),
            L.Pick(
                "Everything is ready. You can change any of this later from the pear menu → KuryUI Settings, " +
                "and bring this tour back from the same menu.",
                "Bạn đã sẵn sàng sử dụng! Mọi thiết lập đều có thể đổi lại sau từ menu góc trên trái → Cài đặt KuryUI, " +
                "hoặc mở lại hướng dẫn này ngay tại đó.")));
    }

    private UIElement Page(UIElement hero, string title, string body, params UIElement[] extras)
    {
        var s = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(54, 22, 54, 0) };
        hero.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        s.Children.Add(new Grid { Children = { hero }, HorizontalAlignment = HorizontalAlignment.Center });

        var t = new TextBlock { Text = title, FontSize = 29, FontWeight = FontWeights.SemiBold, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 24, 0, 0) };
        t.SetResourceReference(TextBlock.FontFamilyProperty, "Font.Display");
        t.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Text");
        s.Children.Add(t);

        var b = new TextBlock { Text = body, FontSize = 15, LineHeight = 23, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, MaxWidth = 520, Margin = new Thickness(0, 12, 0, 0) };
        b.SetResourceReference(TextBlock.ForegroundProperty, "Brush.SecondaryText");
        s.Children.Add(b);

        foreach (var x in extras)
        {
            x.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 14, 0, 0));
            x.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            s.Children.Add(x);
        }
        return s;
    }

    // ----- hero icons: simple line drawings in the accent color on a soft tint (no gradients, no glow) -----
    private static Geometry RR(double x, double y, double w, double h, double r) => new RectangleGeometry(new Rect(x, y, w, h), r, r);
    private static Geometry Dot(double cx, double cy, double r) => new EllipseGeometry(new Point(cx, cy), r, r);
    private static Geometry Seg(double x1, double y1, double x2, double y2) => new LineGeometry(new Point(x1, y1), new Point(x2, y2));
    private static GeometryGroup Group(params Geometry[] parts)
    {
        var g = new GeometryGroup();
        foreach (var p in parts) g.Children.Add(p);
        return g;
    }

    /// <summary>A 48×48 line icon by name, centered in a soft accent-tinted disc.</summary>
    private static UIElement Hero(string name)
    {
        Geometry outline, filled = null;
        switch (name)
        {
            case "dock":      // screen with a menu bar and a Dock
                outline = Group(RR(6, 8, 36, 27, 4.5), Seg(6, 14.5, 42, 14.5), RR(14, 39, 20, 5, 2.5));
                break;
            case "search":
                outline = Group(Dot(21, 21, 12), Seg(29.8, 29.8, 39, 39));
                break;
            case "control":   // two toggles, like the Control Center icon in the menu bar
                outline = Group(RR(8, 9.5, 32, 12, 6), RR(8, 26.5, 32, 12, 6));
                filled = Group(Dot(33.5, 15.5, 3.4), Dot(14.5, 32.5, 3.4));
                break;
            case "stage":     // one app on stage, three waiting at the side
                outline = Group(RR(18, 9, 24, 30, 3.5), RR(6, 11, 7, 8, 2), RR(6, 20, 7, 8, 2), RR(6, 29, 7, 8, 2));
                break;
            case "desktops":  // four desktops side by side
                outline = Group(RR(7, 9, 15, 13, 3.5), RR(26, 9, 15, 13, 3.5), RR(7, 26, 15, 13, 3.5), RR(26, 26, 15, 13, 3.5));
                filled = Group(RR(10.5, 12.5, 8, 6, 1.5));   // a window on the first desktop
                break;
            case "terminal":  // a window with a prompt
                outline = Group(RR(6, 9, 36, 30, 4.5), Seg(13.5, 19.5, 19.5, 25), Seg(19.5, 25, 13.5, 30.5), Seg(24, 31, 33, 31));
                break;
            case "wallpaper": // a picture: sun and hills
                outline = Group(RR(6, 8, 36, 30, 4.5), Dot(32, 17.5, 3.4), Seg(8, 35, 19, 23), Seg(19, 23, 27, 31), Seg(27, 31, 32, 26.5), Seg(32, 26.5, 40, 35));
                break;
            case "language":
                outline = Group(Dot(24, 24, 16), new EllipseGeometry(new Point(24, 24), 7, 16), Seg(8, 24, 40, 24), Seg(24, 8, 24, 40));
                break;
            case "check":
                outline = Group(Dot(24, 24, 17), Seg(15.5, 24.5, 21.5, 30.5), Seg(21.5, 30.5, 33, 18));
                break;
            default:          // "pear": the KuryUI mark in a flat, muted green
                return Disc(Color.FromRgb(0x6F, 0x9A, 0x3D), new Path
                {
                    Data = PearLogo.CreateGeometry(), Fill = new SolidColorBrush(Color.FromRgb(0x6F, 0x9A, 0x3D)),
                    Stretch = Stretch.Uniform, Width = 46, Height = 46,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                });
        }

        var stroke = new Path
        {
            Data = outline, StrokeThickness = 2.3, StrokeLineJoin = PenLineJoin.Round,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
        };
        stroke.SetResourceReference(Shape.StrokeProperty, "Brush.Accent");
        var canvas = new Grid { Width = 48, Height = 48 };
        canvas.Children.Add(stroke);
        if (filled != null)
        {
            var fill = new Path { Data = filled };
            fill.SetResourceReference(Shape.FillProperty, "Brush.Accent");
            canvas.Children.Add(fill);
        }
        return Disc(ThemeManager.Accent, new Viewbox { Width = 52, Height = 52, Child = canvas });
    }

    private static Border Disc(Color tint, UIElement content)
    {
        var disc = new Border
        {
            Width = 104, Height = 104, CornerRadius = new CornerRadius(52),
            Background = new SolidColorBrush(Color.FromArgb(0x26, tint.R, tint.G, tint.B)),
            Child = content,
        };
        // A very slow bob: the page feels alive without being distracting.
        var bob = new TranslateTransform();
        disc.RenderTransform = bob;
        disc.Loaded += (_, _) => bob.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-4, 4, TimeSpan.FromSeconds(3.2))
        {
            AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
        });
        return disc;
    }

    private static string KeysFor(string action, string fallback) =>
        S.Shortcuts?.FirstOrDefault(b => b.Action == action)?.Keys ?? fallback;

    // ----- small building blocks -----
    private static string[] KeysOf(string combo) =>
        (combo ?? "").Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static Border KeyCap(string text)
    {
        var t = new TextBlock { Text = text, FontSize = 13, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        t.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Text");
        var b = new Border { CornerRadius = new CornerRadius(7), Padding = new Thickness(10, 4, 10, 5), MinWidth = 34, BorderThickness = new Thickness(1), Child = t, Margin = new Thickness(0, 0, 0, 0) };
        b.SetResourceReference(Border.BackgroundProperty, "Brush.Field");
        b.SetResourceReference(Border.BorderBrushProperty, "Brush.Separator");
        t.TextAlignment = TextAlignment.Center;
        return b;
    }

    private static UIElement Shortcut(string[] keys, string label)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        for (int i = 0; i < keys.Length; i++)
        {
            if (i > 0)
            {
                var plus = new TextBlock { Text = "+", Margin = new Thickness(7, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center, Opacity = 0.5 };
                plus.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Text");
                row.Children.Add(plus);
            }
            row.Children.Add(KeyCap(keys[i]));
        }
        var l = new TextBlock { Text = "   " + label, FontSize = 14, VerticalAlignment = VerticalAlignment.Center };
        l.SetResourceReference(TextBlock.ForegroundProperty, "Brush.SecondaryText");
        row.Children.Add(l);
        return row;
    }

    private static UIElement Hint(string glyph, string title, string text)
    {
        var icon = new TextBlock { Text = glyph, FontSize = 17, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
        icon.SetResourceReference(TextBlock.FontFamilyProperty, "Font.Icons");
        icon.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Accent");
        var t1 = new TextBlock { Text = title, FontSize = 13, FontWeight = FontWeights.SemiBold };
        t1.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Text");
        var t2 = new TextBlock { Text = text, FontSize = 12.5 };
        t2.SetResourceReference(TextBlock.ForegroundProperty, "Brush.SecondaryText");
        var col = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        col.Children.Add(t1);
        col.Children.Add(t2);
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(icon);
        row.Children.Add(col);
        var chip = new Border { CornerRadius = new CornerRadius(12), Padding = new Thickness(16, 10, 18, 10), Child = row };
        chip.SetResourceReference(Border.BackgroundProperty, "Brush.Field");
        return chip;
    }

    // ===================== language (first step) =====================
    private UIElement LanguagePage()
    {
        var s = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(54, 22, 54, 0), Width = 560 };
        var hero = Hero("language");
        hero.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        s.Children.Add(new Grid { Children = { hero }, HorizontalAlignment = HorizontalAlignment.Center });

        var t = new TextBlock { Text = Loc.T("Choose your language"), FontSize = 29, FontWeight = FontWeights.SemiBold, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 24, 0, 0) };
        t.SetResourceReference(TextBlock.FontFamilyProperty, "Font.Display");
        t.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Text");
        s.Children.Add(t);

        var sub = new TextBlock { Text = Loc.T("KuryUI will use it for its menus, windows and settings."), FontSize = 14, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 8, 0, 16) };
        sub.SetResourceReference(TextBlock.ForegroundProperty, "Brush.SecondaryText");
        s.Children.Add(sub);

        var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3 };
        foreach (var (code, name, _) in Loc.Languages)
        {
            bool on = code == Loc.Current;
            var text = new TextBlock { Text = name, FontSize = 14, FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal, HorizontalAlignment = HorizontalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            var pill = new Border { CornerRadius = new CornerRadius(9), Padding = new Thickness(10, 8, 10, 9), Margin = new Thickness(3), Cursor = Cursors.Hand, Child = text, Tag = "nodrag" };
            if (on) { pill.SetResourceReference(Border.BackgroundProperty, "Brush.Accent"); text.SetResourceReference(TextBlock.ForegroundProperty, "Brush.AccentText"); }
            else { pill.SetResourceReference(Border.BackgroundProperty, "Brush.Field"); text.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Text"); }
            string c = code;
            pill.MouseLeftButtonUp += (_, _) =>
            {
                if (c == Loc.Current) return;
                S.Language = c;
                SettingsStore.Save();
                L.Apply();
                Go(_index, 0);
            };
            grid.Children.Add(pill);
        }
        s.Children.Add(grid);
        return s;
    }

    // ===================== "Make it yours" =====================
    private UIElement PersonalizePage()
    {
        var s = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(40, 20, 40, 0), Width = 580 };

        var title = new TextBlock { Text = L.Pick("Make it yours", "Tùy chỉnh theo ý bạn"), FontSize = 29, FontWeight = FontWeights.SemiBold, TextAlignment = TextAlignment.Center };
        title.SetResourceReference(TextBlock.FontFamilyProperty, "Font.Display");
        title.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Text");
        s.Children.Add(title);

        var sub = new TextBlock { Text = L.Pick("Changes apply right away. You can adjust them any time in Settings.", "Thay đổi có hiệu lực ngay lập tức. Bạn có thể chỉnh lại bất kỳ lúc nào trong Cài đặt."), FontSize = 14, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 8, 0, 16) };
        sub.SetResourceReference(TextBlock.ForegroundProperty, "Brush.SecondaryText");
        s.Children.Add(sub);

        // Language
        s.Children.Add(SettingRow(L.Pick("Language", "Ngôn ngữ"), Segmented(
            new[] { ("en", "English"), ("vi", "Tiếng Việt") },
            () => string.Equals(S.Language, "vi", StringComparison.OrdinalIgnoreCase) ? "vi" : "en",
            v => { S.Language = v; SettingsStore.Save(); })));

        // Appearance
        s.Children.Add(SettingRow(L.Pick("Appearance", "Giao diện"), Segmented(
            new[] { ("System", L.ThemeLabel("System")), ("Light", L.ThemeLabel("Light")), ("Dark", L.ThemeLabel("Dark")), ("Liquid Glass", L.ThemeLabel("Liquid Glass")) },
            () => S.Theme ?? "System",
            v => { S.Theme = v; SettingsStore.Save(); })));

        // Accent color
        s.Children.Add(SettingRow(L.Pick("Accent color", "Màu nhấn"), Swatches()));

        s.Children.Add(Divider());
        s.Children.Add(SwitchRow(L.Pick("Start KuryUI as soon as I sign in", "Khởi động KuryUI ngay khi đăng nhập Windows"), S.StartWithWindows, v => { S.StartWithWindows = v; SettingsStore.Save(); }));
        s.Children.Add(SwitchRow(L.Pick("Windows key opens All Apps instead of Start", "Phím Windows mở Tất cả ứng dụng thay vì Start Menu"), S.ReplaceStartMenu, v => { S.ReplaceStartMenu = v; SettingsStore.Save(); }));
        s.Children.Add(SwitchRow(L.Pick("Hide the Windows taskbar", "Ẩn thanh tác vụ Windows"), S.HideTaskbar, v => { S.HideTaskbar = v; SettingsStore.Save(); }));
        return s;
    }

    // ===================== wallpaper (optional) =====================
    private UIElement WallpaperPage()
    {
        var s = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(36, 20, 36, 0), Width = Width - 72 };

        var titleRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        var title = new TextBlock { Text = L.Pick("Pick a wallpaper", "Chọn hình nền"), FontSize = 29, FontWeight = FontWeights.SemiBold };
        title.SetResourceReference(TextBlock.FontFamilyProperty, "Font.Display");
        title.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Text");
        var pillText = new TextBlock { Text = L.Pick("Optional", "Tùy chọn"), FontSize = 11.5, FontWeight = FontWeights.Medium };
        pillText.SetResourceReference(TextBlock.ForegroundProperty, "Brush.SecondaryText");
        var pill = new Border { CornerRadius = new CornerRadius(9), Padding = new Thickness(9, 2, 9, 3), Margin = new Thickness(12, 7, 0, 0), VerticalAlignment = VerticalAlignment.Center, Child = pillText };
        pill.SetResourceReference(Border.BackgroundProperty, "Brush.Field");
        titleRow.Children.Add(title);
        titleRow.Children.Add(pill);
        s.Children.Add(titleRow);

        var sub = new TextBlock
        {
            Text = L.Pick("Wallpapers from macOS, Windows and Linux, fetched from the internet. Click one to set it, or just continue to keep yours.", "Kho hình nền macOS, Windows và Linux tải từ mạng. Nhấp một tấm để đặt ngay, hoặc bấm Tiếp tục để giữ hình hiện tại."),
            FontSize = 14, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 4),
        };
        sub.SetResourceReference(TextBlock.ForegroundProperty, "Brush.SecondaryText");
        s.Children.Add(sub);

        s.Children.Add(new WallpaperPicker(Math.Max(200, Height - 310)));
        return s;
    }

    private static UIElement Divider()
    {
        var d = new Border { Height = 1, Margin = new Thickness(0, 14, 0, 6) };
        d.SetResourceReference(Border.BackgroundProperty, "Brush.Separator");
        return d;
    }

    private static UIElement SettingRow(string label, UIElement control)
    {
        var g = new Grid { Margin = new Thickness(0, 6, 0, 6), MinHeight = 34 };
        g.ColumnDefinitions.Add(new ColumnDefinition());
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var l = new TextBlock { Text = label, FontSize = 14.5, VerticalAlignment = VerticalAlignment.Center };
        l.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Text");
        control.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        Grid.SetColumn(control, 1);
        g.Children.Add(l);
        g.Children.Add(control);
        return g;
    }

    private static UIElement SwitchRow(string label, bool value, Action<bool> set)
    {
        var cb = new CheckBox { Content = label, IsChecked = value, Margin = new Thickness(0, 7, 0, 7), FontSize = 14.5, Style = (Style)Application.Current.FindResource("Switch") };
        cb.SetResourceReference(Control.ForegroundProperty, "Brush.Text");
        cb.Click += (_, _) => set(cb.IsChecked == true);
        return cb;
    }

    private static UIElement Segmented((string Value, string Label)[] options, Func<string> get, Action<string> set)
    {
        var host = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(3) };
        host.SetResourceReference(Border.BackgroundProperty, "Brush.Field");
        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        host.Child = panel;
        var buttons = new List<(Border Pill, TextBlock Text, string Value)>();

        void Refresh()
        {
            string cur = get();
            foreach (var (pill, text, value) in buttons)
            {
                bool on = value == cur;
                if (on) pill.SetResourceReference(Border.BackgroundProperty, "Brush.Accent"); else pill.Background = Brushes.Transparent;
                if (on) text.SetResourceReference(TextBlock.ForegroundProperty, "Brush.AccentText"); else text.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Text");
            }
        }

        foreach (var (value, label) in options)
        {
            var t = new TextBlock { Text = label, FontSize = 13, FontWeight = FontWeights.Medium, HorizontalAlignment = HorizontalAlignment.Center };
            var pill = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 6, 12, 7), MinWidth = 62, Child = t, Cursor = Cursors.Hand, Background = Brushes.Transparent, Tag = "nodrag" };
            string v = value;
            pill.MouseLeftButtonUp += (_, _) => { set(v); Refresh(); };
            buttons.Add((pill, t, v));
            panel.Children.Add(pill);
        }
        Refresh();
        return host;
    }

    private static UIElement Swatches()
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        var rings = new List<(Ellipse Ring, string Name)>();

        void Refresh()
        {
            string cur = S.Accent ?? "System";
            foreach (var (ring, name) in rings)
            {
                bool on = name == cur || (cur == "System" && name == "Blue");
                ring.StrokeThickness = on ? 2.4 : 0;
            }
        }

        foreach (var (name, color) in ThemeManager.AccentChoices)
        {
            var dot = new Ellipse { Width = 22, Height = 22, Fill = new SolidColorBrush(color) };
            var ring = new Ellipse { Width = 30, Height = 30, Fill = Brushes.Transparent, StrokeThickness = 0 };
            ring.SetResourceReference(Shape.StrokeProperty, "Brush.Text");
            var g = new Grid { Width = 30, Height = 30, Margin = new Thickness(1, 0, 1, 0), Cursor = Cursors.Hand, Background = Brushes.Transparent, ToolTip = L.AccentLabel(name), Tag = "nodrag" };
            g.Children.Add(ring);
            g.Children.Add(dot);
            string n = name;
            g.MouseLeftButtonUp += (_, _) => { S.Accent = n; SettingsStore.Save(); Refresh(); };
            rings.Add((ring, name));
            panel.Children.Add(g);
        }
        Refresh();
        return panel;
    }

    // ===================== buttons =====================
    private static Button FlatButton(string text, Action click)
    {
        var b = new Button { Content = text, Style = (Style)Application.Current.FindResource("FlatButton"), Background = Brushes.Transparent, Padding = new Thickness(14, 7, 14, 8), FontSize = 14 };
        b.Click += (_, _) => click();
        return b;
    }

    private static Button AccentButton(string text, Action click)
    {
        var b = new Button { Content = text, Style = (Style)Application.Current.FindResource("AccentButton"), Padding = new Thickness(22, 8, 22, 9), FontSize = 14, FontWeight = FontWeights.SemiBold };
        b.Click += (_, _) => click();
        return b;
    }
}
