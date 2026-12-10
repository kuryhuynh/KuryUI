using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using KuryUI.Core;
using KuryUI.Native;
using KuryUI.Themes;

namespace KuryUI.Settings;

public partial class SettingsWindow : Shell.OverlayWindow
{
    public sealed class PinRow : INotifyPropertyChanged
    {
        private ImageSource _icon;
        public PinnedApp Pin { get; init; }
        public string Name => Pin.Name;
        public ImageSource Icon { get => _icon; set { _icon = value; PropertyChanged?.Invoke(this, new(nameof(Icon))); } }
        public event PropertyChangedEventHandler PropertyChanged;
    }

    public sealed class ChoiceItem
    {
        public string Value { get; init; }
        public string Label { get; init; }
        public override string ToString() => Label;
    }

    private readonly ObservableCollection<PinRow> _pins = new();
    private readonly DispatcherTimer _saveDebounce = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private bool _loading;

    /// <summary>Frosted glass that stays readable in the light theme.</summary>
    protected override Color GlassTint => ThemeManager.ReadableGlassTint;

    public SettingsWindow() : base(Shell.SurfaceKind.Popup, noActivate: false)
    {
        InitializeComponent();
        if (Loc.Current == "he")
            SettingsPages.FlowDirection = FlowDirection.RightToLeft;
        // On a small or high-DPI screen the fixed 1060x680 is taller than the work area, and CenterScreen
        // then puts the title bar above the top edge where it can't be reached or dragged (issue #66).
        var work = SystemParameters.WorkArea;
        MaxWidth = work.Width; MaxHeight = work.Height;
        Width = Math.Min(Width, work.Width); Height = Math.Min(Height, work.Height);
        MinWidth = Math.Min(640, work.Width); MinHeight = Math.Min(420, work.Height);
        Topmost = false;          // an ordinary window, not an overlay
        ShowInTaskbar = true;
        ToolWindow = false;
        Shell.OwnAppWindow.Track(this, "KuryUI Settings");   // so it can be found again from the Dock and Alt+Tab
        FallbackCornerRadius = 12;
        Shell.GlassChrome.AddCaptionButtons(CaptionButtons, this);
        Shell.GlassChrome.EnableDrag(this, TopBar);
        Shell.GlassChrome.EnableDrag(this, SidebarTop);
        ShowWallpaperInHotCorners();
        PreviewKeyDown += OnPageKey;
        SizeChanged += (_, _) => FitWallpaper();
        Shell.PearLogo.ApplyWindowIcon(this);
        _saveDebounce.Tick += (_, _) => { _saveDebounce.Stop(); SettingsStore.Save(); };
        VersionText.Text = "KuryUI " + (typeof(App).Assembly.GetName().Version?.ToString(3) ?? "");
        PinnedList.ItemsSource = _pins;

        LoadValues();
        WireEvents();
        BuildServices();
        BuildTerminalCommands();
        BuildExplorerTweaks();
        BuildWidgetRows();
        BuildShortcuts();
        BuildTerminalKeys();
        BuildLogoPresets();
        HideInlinePageTitles();
        ApplyGlassLook();
        BuildNav();
        Nav.SelectedIndex = 0;

        SourceInitialized += (_, _) => ApplyTitleBarTheme();
        ThemeManager.ThemeChanged += OnThemeChanged;
        L.LanguageChanged += OnLanguageChanged;
        Closed += (_, _) =>
        {
            ThemeManager.ThemeChanged -= OnThemeChanged;
            L.LanguageChanged -= OnLanguageChanged;
        };

        AppCatalog.Instance.Loaded += OnCatalogLoaded;
        Closed += (_, _) =>
        {
            AppCatalog.Instance.Loaded -= OnCatalogLoaded;
            _pins.Clear();
            AllApps.ItemsSource = null;
            HotScreen.Background = null;
            WallpaperHost.Child = null;
            _wallpaperPicker = null;
            SupportLinks.Children.Clear();
            BankQr.Source = null;
            UpiQr.Source = null;
            _serviceBoxes.Clear();
            _tweakBoxes.Clear();
            IconStyleBox.ItemsSource = null;
            MacIconsKeyBox.Password = "";
            MemoryTrimmer.TrimSoon(600);
        };
        // A widget's own menu (resize, remove) or a drag changes the list while this window is open: redraw the rows.
        Widgets.WidgetHost.Instance.WidgetsChanged += OnWidgetsChanged;
        Closed += (_, _) => Widgets.WidgetHost.Instance.WidgetsChanged -= OnWidgetsChanged;
        FillAllApps();
    }

    private void OnThemeChanged() => Dispatcher.BeginInvoke(() =>
    {
        ApplyGlassLook();
        ApplyTitleBarTheme();
        BuildLogoPresets();
    });

    private void OnLanguageChanged() => Dispatcher.BeginInvoke(() =>
    {
        LoadValues();
        BuildServices();
        BuildTerminalCommands();
        BuildExplorerTweaks();
        BuildShortcuts();
        BuildTerminalKeys();
        BuildLogoPresets();
        BuildNav();
        if (_supportLoaded) { _supportLoaded = false; if (PageSupport.Visibility == Visibility.Visible) _ = LoadSupportAsync(); }
    });

    // Deferred: the event can fire from inside a row's own handler, and the rebuild replaces that row.
    private void OnWidgetsChanged() => Dispatcher.BeginInvoke(BuildWidgetRows);
    private void OnCatalogLoaded() => Dispatcher.BeginInvoke(FillAllApps);

    private void FillAllApps() => AllApps.ItemsSource = AppCatalog.Instance.Apps.ToList();

    private void ApplyTitleBarTheme()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return;
        int dark = ThemeManager.IsDark ? 1 : 0;
        Win32.DwmSetWindowAttribute(hwnd, 20 /*DWMWA_USE_IMMERSIVE_DARK_MODE*/, ref dark, sizeof(int));
    }

    private static AppSettings S => SettingsStore.Current;

    private void LoadValues()
    {
        _loading = true;
        StartWithWindows.IsChecked = S.StartWithWindows;
        HideTaskbar.IsChecked = S.HideTaskbar;
        ShakeToFindCursor.IsChecked = S.ShakeToFindCursor;
        QuickLookBox.IsChecked = S.QuickLook;
        AppSwitcherBox.IsChecked = S.MacAppSwitcher;
        FinderBox.IsChecked = S.FinderOnWinE;
        WindowButtonsBox.IsChecked = S.WindowControlsEnabled;
        WindowButtonsInAppBox.IsChecked = S.InjectWindowControls;
        WindowButtonsInAppBox.IsEnabled = S.WindowControlsEnabled;
        WindowAnimationsBox.IsChecked = S.WindowAnimations;
        WindowAnimationsBox.IsEnabled = S.WindowControlsEnabled;
        MacContextMenuBox.IsChecked = S.MacContextMenu;
        ReplaceStartMenu.IsChecked = S.ReplaceStartMenu;
        AutoCheckUpdates.IsChecked = S.AutoCheckUpdates;
        UpdateStatus.Text = S.LastUpdateCheck > DateTime.MinValue ? L.Pick("Last checked ", "Kiểm tra lần cuối ") + S.LastUpdateCheck.ToLocalTime().ToString("g", L.Culture) : "";

        foreach (ComboBoxItem item in LanguageBox.Items)
            if ((item.Tag as string) == (S.Language ?? "en")) { LanguageBox.SelectedItem = item; break; }
        if (LanguageBox.SelectedItem == null && LanguageBox.Items.Count > 0) LanguageBox.SelectedIndex = 0;

        var themes = new[] { "System", "Light", "Dark", "Liquid Glass" }
            .Select(v => new ChoiceItem { Value = v, Label = L.ThemeLabel(v) }).ToList();
        ThemeBox.ItemsSource = themes;
        ThemeBox.DisplayMemberPath = nameof(ChoiceItem.Label);
        ThemeBox.SelectedItem = themes.FirstOrDefault(t => string.Equals(t.Value, S.Theme, StringComparison.OrdinalIgnoreCase)) ?? themes[0];

        var accents = ThemeManager.AccentNames
            .Select(v => new ChoiceItem { Value = v, Label = L.AccentLabel(v) }).ToList();
        AccentBox.ItemsSource = accents;
        AccentBox.DisplayMemberPath = nameof(ChoiceItem.Label);
        AccentBox.SelectedItem = accents.FirstOrDefault(a => string.Equals(a.Value, S.Accent, StringComparison.OrdinalIgnoreCase)) ?? accents[0];

        EfficiencyModeBox.SelectedIndex = S.EfficiencyMode switch { "On" => 1, "Off" => 2, _ => 0 };
        UseBlur.IsChecked = S.UseBlur;
        TerminalOpacity.Value = S.TerminalOpacity;
        TerminalDropdown.IsChecked = S.TerminalDropdown;
        TerminalDropdownAutoHide.IsChecked = S.TerminalDropdownAutoHide;
        FillTerminalShells();
        AllApps.Text = L.Get("ChooseInstalledApp");

        MenuBarEnabled.IsChecked = S.MenuBarEnabled;
        MenuBarAllDisplays.IsChecked = S.MenuBarAllDisplays;
        MenuBarAutoHide.IsChecked = S.MenuBarAutoHide;
        MenuBarRevealDelay.Value = S.MenuBarRevealDelayMs;
        MenuBarCornerIgnore.Value = S.MenuBarCornerIgnoreWidth;
        ClockShowDate.IsChecked = S.ClockShowDate;
        ClockShowSeconds.IsChecked = S.ClockShowSeconds;
        Clock24Hour.IsChecked = S.Clock24Hour;
        ClockCentered.IsChecked = S.ClockCentered;
        ShowBatteryPercent.IsChecked = S.ShowBatteryPercent;
        WeatherCityBox.Text = S.WeatherCity ?? "";
        ExternalStatusItemsBox.IsChecked = S.ExternalStatusItems;
        ClipboardHistoryBox.IsChecked = S.ClipboardHistory;

        var iconStyles = new[] { IconStyles.Original, IconStyles.BigSur, IconStyles.WhiteSur }
            .Select(v => new ChoiceItem { Value = v, Label = L.IconStyleLabel(v) }).ToList();
        IconStyleBox.ItemsSource = iconStyles;
        IconStyleBox.DisplayMemberPath = nameof(ChoiceItem.Label);
        string globalStyle = IconStyles.Global == IconStyles.Mixed ? IconStyles.WhiteSur : IconStyles.Global;
        IconStyleBox.SelectedItem = iconStyles.FirstOrDefault(i => i.Value == globalStyle) ?? iconStyles[0];
        ClipboardImagesBox.IsChecked = S.ClipboardImages;
        MenuBarShowNotifications.IsChecked = S.MenuBarShowNotifications;
        CustomNotifications.IsChecked = S.CustomNotifications;
        NotificationSonoma.IsChecked = !string.Equals(S.NotificationStyle, "BigSur", StringComparison.OrdinalIgnoreCase);
        MenuBarShowDisks.IsChecked = S.MenuBarShowDisks;
        MenuBarShowInputSource.IsChecked = S.MenuBarShowInputSource;
        MenuBarShowBrightness.IsChecked = S.MenuBarShowBrightness;
        MenuBarShowPrivacy.IsChecked = S.MenuBarShowPrivacy;
        MacIconsEnabledBox.IsChecked = S.MacIconsEnabled;
        MacIconsKeyBox.Password = S.MacIconsApiKey ?? "";

        DockEnabled.IsChecked = S.DockEnabled;
        DockIconSize.Value = S.DockIconSize;
        DockCornerRadius.Value = S.DockCornerRadius < 0 ? 14 : Math.Min(S.DockCornerRadius, DockCornerRadius.Maximum);
        DockMagnification.IsChecked = S.DockMagnification;
        DockMagnifiedSize.Value = S.DockMagnifiedSize;
        DockAutoHide.IsChecked = S.DockAutoHide;
        DockShowRunningApps.IsChecked = S.DockShowRunningApps;
        WindowNumberShortcuts.IsChecked = S.WindowNumberShortcuts;
        VirtualDesktopShortcuts.IsChecked = S.VirtualDesktopShortcuts;

        LauncherEnabled.IsChecked = S.LauncherEnabled;
        HotkeyBox.Text = S.LauncherHotkey;
        foreach (ComboBoxItem i in HotkeyBox.Items) if ((string)i.Content == S.LauncherHotkey) HotkeyBox.SelectedItem = i;
        LauncherSearchFiles.IsChecked = S.LauncherSearchFiles;


        LeftEdgeSwitcherEnabled.IsChecked = S.LeftEdgeSwitcher;
        StageManagerEnabled.IsChecked = KuryUI.StageManager.StageManager.Instance.Enabled;
        StageStripOnlyAtEdge.IsChecked = S.StageStripOnlyAtEdge;
        DockShowAllApps.IsChecked = S.DockShowAllApps;
        DockShowMissionControl.IsChecked = S.DockShowMissionControl;
        ShelfEnabledBox.IsChecked = S.ShelfEnabled;
        ShelfEdgeTabBox.IsChecked = S.ShelfEdgeTab;
        WidgetsEnabledBox.IsChecked = S.WidgetsEnabled;
        AllAppsFoldersFirst.IsChecked = S.AllAppsFoldersFirst;
        foreach (ComboBoxItem i in AllAppsHotkeyBox.Items) if ((string)i.Content == S.AllAppsHotkey) AllAppsHotkeyBox.SelectedItem = i;
        foreach (var (box, value) in new[] { (HotTL, S.HotCornerTopLeft), (HotTR, S.HotCornerTopRight), (HotBL, S.HotCornerBottomLeft), (HotBR, S.HotCornerBottomRight) })
            FillHotCorner(box, value);
        TransparencyWarning.Visibility = Backdrop.SystemTransparencyEnabled ? Visibility.Collapsed : Visibility.Visible;

        ReloadPins();
        _loading = false;
    }

    private void EnableTransparency_Click(object sender, RoutedEventArgs e)
    {
        Backdrop.SetSystemTransparency(true);
        TransparencyWarning.Visibility = Visibility.Collapsed;
    }

    private void WireEvents()
    {
        void Bool(ToggleButton box, Action<bool> set) => box.Click += (_, _) => { set(box.IsChecked == true); Changed(); };

        Bool(StartWithWindows, v => S.StartWithWindows = v);
        Bool(HideTaskbar, v => S.HideTaskbar = v);
        Bool(ShakeToFindCursor, v => S.ShakeToFindCursor = v);
        Bool(QuickLookBox, v => S.QuickLook = v);
        Bool(AppSwitcherBox, v => S.MacAppSwitcher = v);
        Bool(FinderBox, v => S.FinderOnWinE = v);
        Bool(WindowButtonsBox, v => { S.WindowControlsEnabled = v; WindowButtonsInAppBox.IsEnabled = v; WindowAnimationsBox.IsEnabled = v; });
        Bool(WindowAnimationsBox, v => S.WindowAnimations = v);
        Bool(WindowButtonsInAppBox, v => S.InjectWindowControls = v);
        Bool(MacContextMenuBox, v => S.MacContextMenu = v);
        Bool(ReplaceStartMenu, v => S.ReplaceStartMenu = v);
        Bool(AutoCheckUpdates, v => S.AutoCheckUpdates = v);
        Bool(UseBlur, v => S.UseBlur = v);
        TerminalShellBox.SelectionChanged += (_, _) =>
        {
            if (_loading || TerminalShellBox.SelectedItem is not ComboBoxItem item) return;
            S.TerminalShell = item.Tag as string ?? "";
            Changed();
        };
        Bool(TerminalDropdown, v => S.TerminalDropdown = v);
        Bool(TerminalDropdownAutoHide, v => S.TerminalDropdownAutoHide = v);
        TerminalOpacity.ValueChanged += (_, e) => { if (_loading) return; S.TerminalOpacity = (int)Math.Round(e.NewValue); Changed(); };
        Bool(MenuBarEnabled, v => S.MenuBarEnabled = v);
        Bool(MenuBarAllDisplays, v => S.MenuBarAllDisplays = v);
        Bool(MenuBarAutoHide, v => S.MenuBarAutoHide = v);
        MenuBarRevealDelay.ValueChanged += (_, e) => { if (_loading) return; S.MenuBarRevealDelayMs = (int)Math.Round(e.NewValue); Changed(); };
        MenuBarCornerIgnore.ValueChanged += (_, e) => { if (_loading) return; S.MenuBarCornerIgnoreWidth = (int)Math.Round(e.NewValue); Changed(); };
        Bool(ClockShowDate, v => S.ClockShowDate = v);
        Bool(ClockShowSeconds, v => S.ClockShowSeconds = v);
        Bool(Clock24Hour, v => S.Clock24Hour = v);
        Bool(ClockCentered, v => S.ClockCentered = v);
        WeatherCityBox.TextChanged += (_, _) => { if (_loading) return; S.WeatherCity = WeatherCityBox.Text.Trim(); Changed(); };
        Bool(ShowBatteryPercent, v => S.ShowBatteryPercent = v);
        ExternalStatusItemsBox.Click += (_, _) => { if (ExternalStatusItemsBox.IsChecked == true) MenuBar.MenuBarWindow.EnsureSampleFile(); };
        ExternalOpenFolderButton.Click += (_, _) => MenuBar.MenuBarWindow.OpenExternalItemsFolder();
        ExternalExampleButton.Click += (_, _) => MenuBar.MenuBarWindow.OpenExternalItemsFolder(MenuBar.MenuBarWindow.CreateExampleScript());
        Bool(ExternalStatusItemsBox, v => S.ExternalStatusItems = v);
        Bool(ClipboardHistoryBox, v => S.ClipboardHistory = v);
        Bool(ClipboardImagesBox, v => S.ClipboardImages = v);
        Bool(MenuBarShowNotifications, v => S.MenuBarShowNotifications = v);
        Bool(CustomNotifications, v => S.CustomNotifications = v);
        Bool(NotificationSonoma, v => S.NotificationStyle = v ? "Sonoma" : "BigSur");
        Bool(MenuBarShowDisks, v => S.MenuBarShowDisks = v);
        Bool(MenuBarShowInputSource, v => S.MenuBarShowInputSource = v);
        Bool(MenuBarShowBrightness, v => S.MenuBarShowBrightness = v);
        Bool(MenuBarShowPrivacy, v => S.MenuBarShowPrivacy = v);
        IconStyleBox.SelectionChanged += async (_, _) =>
        {
            if (_loading || IconStyleBox.SelectedItem is not ChoiceItem item) return;
            S.IconStyle = item.Value;
            // Choosing a style for everything also sets every app back to it: earlier per-app choices and hand-picked icons are dropped.
            S.IconStyleOverrides = new();
            S.MacIconOverrides = new();
            IconStyleStatus.Text = "";
            if (S.IconStyle is IconStyles.WhiteSur or IconStyles.Mixed)
            {
                try
                {
                    if (AppCatalog.Instance.Apps.Count == 0) await AppCatalog.Instance.LoadAsync();
                    bool done = false;
                    var (found, total) = await WhiteSurIcons.BuildAllAsync(new Progress<string>(m => { if (!done) IconStyleStatus.Text = m; }));
                    done = true;
                    IconStyleStatus.Text = L.Pick(
                        $"{found} of {total} apps have a WhiteSur icon; the rest got a Big Sur tile.",
                        $"Có {found}/{total} ứng dụng dùng biểu tượng WhiteSur; các ứng dụng còn lại dùng nền Big Sur.");
                }
                catch (Exception ex)
                {
                    IconStyleStatus.Text = L.Pick("Could not get the WhiteSur icons: ", "Không thể tải biểu tượng WhiteSur: ") + ex.Message;
                }
            }
            Native.ShellIcons.InvalidateAll();
            SettingsStore.Save(raiseEvent: false);
            MacIcons.RaiseChanged();
        };
        Bool(MacIconsEnabledBox, v => { S.MacIconsEnabled = v; RefreshMacIcons(); });
        MacIconsKeyBox.PasswordChanged += (_, _) => { if (_loading) return; S.MacIconsApiKey = MacIconsKeyBox.Password.Trim(); Changed(); };
        Bool(DockEnabled, v => S.DockEnabled = v);
        Bool(DockMagnification, v => S.DockMagnification = v);
        Bool(DockAutoHide, v => S.DockAutoHide = v);
        Bool(DockShowRunningApps, v => S.DockShowRunningApps = v);
        Bool(WindowNumberShortcuts, v => S.WindowNumberShortcuts = v);
        Bool(VirtualDesktopShortcuts, v => S.VirtualDesktopShortcuts = v);
        Bool(LauncherEnabled, v => S.LauncherEnabled = v);
        Bool(LauncherSearchFiles, v => S.LauncherSearchFiles = v);
        Bool(DockShowAllApps, v => S.DockShowAllApps = v);
        Bool(LeftEdgeSwitcherEnabled, v => S.LeftEdgeSwitcher = v);
        Bool(DockShowMissionControl, v => S.DockShowMissionControl = v);
        Bool(AllAppsFoldersFirst, v => S.AllAppsFoldersFirst = v);
        Bool(ShelfEnabledBox, v => S.ShelfEnabled = v);
        Bool(ShelfEdgeTabBox, v => S.ShelfEdgeTab = v);
        Bool(WidgetsEnabledBox, v => S.WidgetsEnabled = v);
        WidgetsResetButton.Click += (_, _) => Widgets.WidgetHost.Instance.ResetPositions();
        Bool(StageStripOnlyAtEdge, v => S.StageStripOnlyAtEdge = v);
        StageManagerEnabled.Click += (_, _) => KuryUI.StageManager.StageManager.Instance.SetEnabled(StageManagerEnabled.IsChecked == true);
        AllAppsHotkeyBox.SelectionChanged += (_, _) =>
        {
            if (_loading || AllAppsHotkeyBox.SelectedItem is not ComboBoxItem item) return;
            S.AllAppsHotkey = (string)item.Content;
            Changed();
        };
        HotTL.SelectionChanged += (_, _) => HotCornerPicked(HotTL, () => S.HotCornerTopLeft, v => S.HotCornerTopLeft = v);
        HotTR.SelectionChanged += (_, _) => HotCornerPicked(HotTR, () => S.HotCornerTopRight, v => S.HotCornerTopRight = v);
        HotBL.SelectionChanged += (_, _) => HotCornerPicked(HotBL, () => S.HotCornerBottomLeft, v => S.HotCornerBottomLeft = v);
        HotBR.SelectionChanged += (_, _) => HotCornerPicked(HotBR, () => S.HotCornerBottomRight, v => S.HotCornerBottomRight = v);

        LanguageBox.SelectionChanged += (_, _) =>
        {
            if (_loading || LanguageBox.SelectedItem is not ComboBoxItem item) return;
            S.Language = item.Tag as string ?? "en";
            Changed();
        };
        ThemeBox.SelectionChanged += (_, _) => { if (!_loading && ThemeBox.SelectedItem is ChoiceItem c) { S.Theme = c.Value; Changed(); } };
        AccentBox.SelectionChanged += (_, _) => { if (!_loading && AccentBox.SelectedItem is ChoiceItem c) { S.Accent = c.Value; Changed(); } };
        EfficiencyModeBox.SelectionChanged += (_, _) =>
        {
            if (_loading || EfficiencyModeBox.SelectedItem is not ComboBoxItem item) return;
            S.EfficiencyMode = item.Tag as string ?? "Auto";
            Changed();
        };
        HotkeyBox.SelectionChanged += (_, _) =>
        {
            if (_loading || HotkeyBox.SelectedItem is not ComboBoxItem item) return;
            S.LauncherHotkey = (string)item.Content;
            Changed();
            Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
                HotkeyError.Visibility = App.Instance.LauncherHotkeyOk ? Visibility.Collapsed : Visibility.Visible);
        };
        DockIconSize.ValueChanged += (_, e) => { if (_loading) return; S.DockIconSize = e.NewValue; Changed(); };
        DockCornerRadius.ValueChanged += (_, e) => { if (_loading) return; S.DockCornerRadius = Math.Round(e.NewValue); Changed(); };
        DockMagnifiedSize.ValueChanged += (_, e) => { if (_loading) return; S.DockMagnifiedSize = e.NewValue; Changed(); };
    }

    private void Changed()
    {
        if (_loading) return;
        _saveDebounce.Stop();
        _saveDebounce.Start();
    }

    /// <summary>The shells found on this PC, so the terminal's starting shell can be chosen.</summary>
    private void FillTerminalShells()
    {
        TerminalShellBox.Items.Clear();
        TerminalShellBox.Items.Add(new ComboBoxItem { Content = L.Get("TerminalShellAuto"), Tag = "" });
        foreach (var shell in Terminal.ShellCatalog.All())
            TerminalShellBox.Items.Add(new ComboBoxItem { Content = shell.Name, Tag = shell.Id, ToolTip = shell.Exe });
        TerminalShellBox.SelectedIndex = 0;
        foreach (ComboBoxItem i in TerminalShellBox.Items) if ((i.Tag as string ?? "") == (S.TerminalShell ?? "")) TerminalShellBox.SelectedItem = i;
    }

    // ---------- top-left Menu Bar logo ----------
    private void BuildLogoPresets()
    {
        if (LogoPresetsPanel == null) return;
        LogoPresetsPanel.Children.Clear();

        string current = S.MenuBarLogo ?? "Pear";
        var customImg = Shell.PearLogo.LoadCustomImage(S.MenuBarLogoPath);
        LogoCustomName.Text = string.Equals(current, "Custom", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(S.MenuBarLogoPath)
            ? Path.GetFileName(S.MenuBarLogoPath)
            : "";

        void AddPreset(string id, string label, UIElement icon)
        {
            bool selected = string.Equals(current, id, StringComparison.OrdinalIgnoreCase);
            var title = new TextBlock
            {
                Text = label, FontSize = 12, FontWeight = selected ? FontWeights.SemiBold : FontWeights.Normal,
                HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 0),
            };
            var stack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            stack.Children.Add(new Grid { Width = 24, Height = 24, HorizontalAlignment = HorizontalAlignment.Center, Children = { icon } });
            stack.Children.Add(title);

            var card = new Border
            {
                MinWidth = 104, Padding = new Thickness(12, 10, 12, 10), Margin = new Thickness(0, 0, 8, 6),
                CornerRadius = new CornerRadius(10), Cursor = Cursors.Hand,
                BorderThickness = new Thickness(selected ? 1.5 : 1),
                Child = stack,
            };
            card.SetResourceReference(Border.BackgroundProperty, selected ? "Brush.ControlHover" : "Brush.ControlBg");
            card.SetResourceReference(Border.BorderBrushProperty, selected ? "Brush.Accent" : "Brush.ControlBorder");
            card.MouseLeftButtonUp += (_, _) =>
            {
                if (id == "Custom" && customImg == null) { BrowseLogo_Click(null, null); return; }
                S.MenuBarLogo = id;
                SettingsStore.Save();
                BuildLogoPresets();
            };
            LogoPresetsPanel.Children.Add(card);
        }

        UIElement VectorPreview(string preset)
        {
            var path = new System.Windows.Shapes.Path { Data = Shell.PearLogo.GeometryForPreset(preset), Stretch = Stretch.Uniform };
            path.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "Brush.Text");
            return new Viewbox { Width = 20, Height = 20, Child = new Canvas { Width = 16, Height = 16, Children = { path } } };
        }

        AddPreset("Pear", L.LogoLabel("Pear"), VectorPreview("Pear"));
        AddPreset("Apple", L.LogoLabel("Apple"), VectorPreview("Apple"));
        AddPreset("Windows", L.LogoLabel("Windows"), VectorPreview("Windows"));

        UIElement customPreview = customImg != null
            ? new Image { Source = customImg, Width = 22, Height = 22, Stretch = Stretch.Uniform }
            : new TextBlock { Text = "\uEB9F", FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 18, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Opacity = 0.7 };
        AddPreset("Custom", L.LogoLabel("Custom"), customPreview);
    }

    private void BrowseLogo_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = L.Pick("Choose Menu Bar Logo Image", "Chọn ảnh biểu tượng thanh menu"),
            Filter = L.Pick("Images|*.png;*.jpg;*.jpeg;*.bmp;*.ico;*.webp;*.gif|All files|*.*", "Hình ảnh|*.png;*.jpg;*.jpeg;*.bmp;*.ico;*.webp;*.gif|Tất cả tệp|*.*"),
        };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            string stored = Shell.PearLogo.StoreCustomImage(dlg.FileName);
            if (Shell.PearLogo.LoadCustomImage(stored) == null) return;
            S.MenuBarLogoPath = stored;
            S.MenuBarLogo = "Custom";
            SettingsStore.Save();
            BuildLogoPresets();
        }
        catch { }
    }

    private void ResetLogo_Click(object sender, RoutedEventArgs e)
    {
        S.MenuBarLogo = "Pear";
        SettingsStore.Save();
        BuildLogoPresets();
    }

    // ---------- File Explorer tweaks ----------
    private void BuildExplorerTweaks()
    {
        ExplorerTweaksList.Children.Clear();
        for (int i = 0; i < ExplorerTweaks.All.Count; i++)
        {
            var t = ExplorerTweaks.All[i];
            var (title, desc) = L.ExplorerTweakText(i, t.Title, t.Description);
            AddOption(ExplorerTweaksList, title, desc, ExplorerTweaks.IsApplied(t), out var box);
            box.Click += (_, _) => ExplorerTweaks.Set(t, box.IsChecked == true);
        }
    }

    // ---------- desktop widgets ----------
    private static string WidgetKindLabel(string kind) => kind == "Stats" ? "System Stats" : kind == "Year" ? "Year Progress" : kind == "SpeedTest" ? "Speed Test" : kind; // Clock, Calendar, Battery

    /// <summary>
    /// One row per widget kind: a switch that adds it to the desktop or removes every widget of that kind, and its size.
    /// WidgetHost saves the list itself (without the settings event), so these rows never call <see cref="Changed"/>.
    /// </summary>
    private void BuildWidgetRows()
    {
        bool wasLoading = _loading;
        _loading = true;   // filling the size lists must not count as a choice
        WidgetsList.Children.Clear();
        var list = S.Widgets ?? new List<Widgets.WidgetPlacement>();
        foreach (var k in Widgets.WidgetLayout.Kinds)
        {
            string kind = k;
            string label = Loc.T(WidgetKindLabel(kind));
            var placements = list.Where(p => p.Kind == kind).ToList();
            bool has = placements.Count > 0;
            string size = has ? Widgets.WidgetLayout.NormalizeSize(placements[0].Size) : "Small";

            var box = new CheckBox { Content = label, IsChecked = has, VerticalAlignment = VerticalAlignment.Center };
            var sizeBox = new ComboBox { Style = (Style)FindResource("MacCombo"), MinWidth = 120, VerticalAlignment = VerticalAlignment.Center, IsEnabled = has };
            foreach (var option in new[] { "Small", "Medium" })
            {
                var item = new ComboBoxItem { Tag = option, Content = Loc.T(option) };
                sizeBox.Items.Add(item);
                if (option == size) sizeBox.SelectedItem = item;
            }
            System.Windows.Automation.AutomationProperties.SetName(sizeBox, Loc.F("{0} widget size", label));
            Grid.SetColumn(sizeBox, 1);

            box.Click += (_, _) =>
            {
                if (box.IsChecked == true)
                    Widgets.WidgetHost.Instance.Add(kind, (sizeBox.SelectedItem as ComboBoxItem)?.Tag as string ?? "Small");
                else
                    Widgets.WidgetHost.Instance.RemoveKind(kind);
            };
            sizeBox.SelectionChanged += (_, _) =>
            {
                if (_loading || sizeBox.SelectedItem is not ComboBoxItem item) return;
                string chosen = (string)item.Tag;
                foreach (var p in (S.Widgets ?? new()).Where(p => p.Kind == kind).ToList())
                    Widgets.WidgetHost.Instance.Resize(p.Id, chosen);
            };

            var row = new Grid { Style = (Style)FindResource("Row") };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.Children.Add(box);
            row.Children.Add(sizeBox);
            WidgetsList.Children.Add(new Separator());
            WidgetsList.Children.Add(row);
        }
        WidgetsResetButton.IsEnabled = list.Count > 0;
        _loading = wasLoading;
    }

    // ---------- terminal commands (wg, update) ----------
    private void BuildTerminalCommands()
    {
        TerminalCommandsList.Children.Clear();
        void Row(string command, string runs, string text, bool first)
        {
            if (!first) TerminalCommandsList.Children.Add(new Separator());
            var grid = new Grid { Margin = new Thickness(0, 3, 0, 3) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(300) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var cmd = new TextBlock { Text = command, FontFamily = new FontFamily("Cascadia Mono, Consolas"), FontWeight = FontWeights.SemiBold, FontSize = 12.5 };
            var what = new TextBlock { Text = runs, FontFamily = new FontFamily("Cascadia Mono, Consolas"), FontSize = 12, Opacity = 0.7, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 0, 16, 0) };
            var desc = new TextBlock { Text = text, FontSize = 12, Opacity = 0.7, TextWrapping = TextWrapping.Wrap };
            Grid.SetColumn(what, 1);
            Grid.SetColumn(desc, 2);
            grid.Children.Add(cmd);
            grid.Children.Add(what);
            grid.Children.Add(desc);
            TerminalCommandsList.Children.Add(grid);
        }

        Row("update", "Windows Update", L.Pick("Install Windows updates quietly in the background (asks for administrator rights)", "Cài đặt bản cập nhật Windows ngầm trong nền (cần quyền quản trị)"), true);
        Row("update all", "Windows Update", L.Pick("Install everything: regular and optional updates (preview updates, drivers). \"update optional\" does the same", "Cài tất cả bản cập nhật thường và tùy chọn (driver, bản xem trước). \"update optional\" có tác dụng tương tự"), false);
        Row("info", "KuryUI", L.Pick("Show a summary of this PC: system, CPU, memory, disks and more", "Hiển thị tóm tắt cấu hình máy: hệ điều hành, CPU, RAM, ổ đĩa..."), false);
        foreach (var c in Core.TerminalCommands.WgCommands)
            Row("wg " + c.Alias, "winget " + c.WingetArgs, L.WgDesc(c.Alias, c.Description), false);
    }

    // ---------- keyboard shortcuts ----------
    private void BuildShortcuts()
    {
        ShortcutsList.Children.Clear();
        var list = S.Shortcuts ??= Shell.Shortcuts.Defaults();
        if (list.Count == 0)
            ShortcutsList.Children.Add(new TextBlock { Text = L.Get("NoShortcutsYet"), Style = (Style)FindResource("Hint"), Margin = new Thickness(2, 6, 2, 6) });

        foreach (var b in list.ToList())
        {
            if (ShortcutsList.Children.Count > 0) ShortcutsList.Children.Add(new Separator());
            var action = Shell.ShortcutActions.Find(b.Action);

            var keys = new Border
            {
                CornerRadius = new CornerRadius(6), Padding = new Thickness(8, 3, 8, 3), MinWidth = 120, VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = b.Keys, FontFamily = new FontFamily("Cascadia Mono, Consolas"), FontSize = 12.5, HorizontalAlignment = HorizontalAlignment.Center },
            };
            keys.SetResourceReference(Border.BackgroundProperty, "Brush.Hover");

            string what = action == null ? L.Get("UnknownAction") : L.ShortcutTitle(action.Id, action.Title);
            if (action != null && action.Arg != Shell.ArgKind.None && !string.IsNullOrWhiteSpace(b.Arg)) what += ": " + b.Arg;
            var label = new TextBlock { Text = what, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(12, 0, 12, 0), ToolTip = what };
            Grid.SetColumn(label, 1);

            var on = new CheckBox { IsChecked = b.Enabled, VerticalAlignment = VerticalAlignment.Center, ToolTip = L.Pick("Turn this shortcut on or off", "Bật hoặc tắt phím tắt này"), Margin = new Thickness(0, 0, 8, 0) };
            on.Click += (_, _) => { b.Enabled = on.IsChecked == true; Changed(); };
            Grid.SetColumn(on, 2);

            var edit = new Button { Content = L.Get("Edit"), Style = (Style)FindResource("FlatButton"), Margin = new Thickness(0, 0, 6, 0) };
            edit.Click += (_, _) => EditShortcut(b);
            Grid.SetColumn(edit, 3);
            var remove = new Button { Content = L.Get("Remove"), Style = (Style)FindResource("FlatButton") };
            remove.Click += (_, _) => { S.Shortcuts.Remove(b); Changed(); BuildShortcuts(); };
            Grid.SetColumn(remove, 4);

            var row = new Grid { Margin = new Thickness(0, 4, 0, 4) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            for (int i = 0; i < 3; i++) row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.Children.Add(keys); row.Children.Add(label); row.Children.Add(on); row.Children.Add(edit); row.Children.Add(remove);
            ShortcutsList.Children.Add(row);
        }
    }

    /// <summary>A pill-shaped Dock: the value is cut down to half the plate's height, so it stays a capsule at any icon size.</summary>
    private void DockCapsule_Click(object sender, RoutedEventArgs e)
    {
        S.DockCornerRadius = 999;
        _loading = true; DockCornerRadius.Value = DockCornerRadius.Maximum; _loading = false;
        Changed();
    }

    private void DockCornerDefault_Click(object sender, RoutedEventArgs e)
    {
        S.DockCornerRadius = -1;
        _loading = true; DockCornerRadius.Value = 14; _loading = false;
        Changed();
    }

    private async void CheckUpdates_Click(object sender, RoutedEventArgs e)
    {
        CheckUpdatesButton.IsEnabled = false;
        UpdateStatus.Text = L.Get("Checking");
        UpdateStatus.Text = await App.Instance.CheckForUpdates(manual: true);
        CheckUpdatesButton.IsEnabled = true;
    }

    // ---------- support and contributors ----------
    private bool _supportLoaded;

    private void SupportLink_Click(object sender, RoutedEventArgs e)
    {
        string url = sender == StarButton ? ProjectInfo.RepoUrl
            : sender == IssuesButton ? ProjectInfo.RepoUrl + "/issues/new/choose"
            : sender == ContributeButton ? ProjectInfo.RepoUrl + "/blob/main/CONTRIBUTING.md"
            : sender == AllContributorsButton ? ProjectInfo.RepoUrl + "/graphs/contributors"
            : (sender as FrameworkElement)?.Tag as string;
        if (!string.IsNullOrEmpty(url) && Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps) Core.Launch.Open(u.AbsoluteUri);
    }

    // ---------- more apps by the developer ----------
    private bool _otherAppsShown;

    /// <summary>Shows the built-in list at once, then swaps in the newer list from the repository if there is one.</summary>
    private async Task LoadOtherAppsAsync()
    {
        if (_otherAppsShown) return;
        _otherAppsShown = true;
        FillOtherApps(ProjectInfo.BuiltInApps());
        try
        {
            var latest = await ProjectInfo.GetOtherAppsAsync();
            if (latest.Count > 0) FillOtherApps(latest);
        }
        catch { }
    }

    private void FillOtherApps(List<OtherApp> apps)
    {
        OtherAppsPanel.Children.Clear();
        foreach (var app in apps) OtherAppsPanel.Children.Add(MakeAppCard(app));
    }

    private FrameworkElement MakeAppCard(OtherApp app)
    {
        // icon: a rounded tile with the app's picture (a glyph until it loads, or if it can't)
        var photo = new ImageBrush { Stretch = Stretch.Uniform };
        var tile = new Border { Width = 52, Height = 52, CornerRadius = new CornerRadius(12), VerticalAlignment = VerticalAlignment.Top, Background = photo, ClipToBounds = true };
        var fallback = new TextBlock { Text = "", FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 22, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Opacity = 0.6 };
        var frame = new Grid { Width = 52, Height = 52, Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Top };
        var plate = new Border { CornerRadius = new CornerRadius(12) };
        plate.SetResourceReference(Border.BackgroundProperty, "Brush.Hover");
        frame.Children.Add(plate);
        frame.Children.Add(fallback);
        frame.Children.Add(tile);
        _ = LoadAppIconAsync(app.Icon, photo, fallback);

        var name = new TextBlock { Text = app.Name, FontSize = 14, FontWeight = FontWeights.SemiBold };
        var platforms = new TextBlock { Text = app.Platforms, Style = (Style)FindResource("Hint"), FontSize = 11, Margin = new Thickness(0, 1, 0, 0) };
        var tagline = new TextBlock { Text = app.Tagline, Style = (Style)FindResource("Hint"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 8) };
        var links = new WrapPanel();
        foreach (var link in app.Links)
        {
            var b = new Button { Content = link.Title, Style = (Style)FindResource("FlatButton"), Margin = new Thickness(0, 0, 6, 6), Tag = link.Url, FontSize = 12 };
            b.Click += SupportLink_Click;
            links.Children.Add(b);
        }

        var text = new StackPanel();
        text.Children.Add(name); text.Children.Add(platforms); text.Children.Add(tagline); text.Children.Add(links);
        var row = new Grid { Margin = new Thickness(6) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(text, 1);
        row.Children.Add(frame);
        row.Children.Add(text);

        var card = new Border { Margin = new Thickness(0, 0, 0, 10), Padding = new Thickness(8), CornerRadius = new CornerRadius(12), Child = row };
        card.SetResourceReference(Border.BorderBrushProperty, "Brush.Separator");
        card.BorderThickness = new Thickness(1);
        return card;
    }

    private static async Task LoadAppIconAsync(string url, ImageBrush target, UIElement fallback)
    {
        if (string.IsNullOrEmpty(url)) return;
        var bytes = await ProjectInfo.GetImageAsync(url);
        if (bytes == null) return;
        try
        {
            var img = new System.Windows.Media.Imaging.BitmapImage();
            img.BeginInit();
            img.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
            img.DecodePixelWidth = 160;   // the pictures are up to 1024 px: keep only what is needed
            img.StreamSource = new MemoryStream(bytes);
            img.EndInit();
            img.Freeze();
            target.ImageSource = img;
            fallback.Visibility = Visibility.Collapsed;
        }
        catch { }
    }

    private void CopyUpi_Click(object sender, RoutedEventArgs e)
    {
        try { Clipboard.SetText(ProjectInfo.UpiId); UpiCopied.Text = L.Get("Copied"); }
        catch { UpiCopied.Text = L.Get("CouldNotCopy"); }
    }

    /// <summary>Loads the bundled MB Bank VietQR image and generates the original author's UPI QR code locally.</summary>
    private void ShowQrCodes()
    {
        BankStkText.Text = ProjectInfo.BankAccountNumber;
        BankOwnerText.Text = $"{ProjectInfo.BankName} · {ProjectInfo.BankAccountName}";
        try
        {
            using var s = typeof(App).Assembly.GetManifestResourceStream("KuryUI.bank-qr.jpg");
            if (s != null)
            {
                var img = new System.Windows.Media.Imaging.BitmapImage();
                img.BeginInit();
                img.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                img.DecodePixelWidth = 360;
                img.StreamSource = s;
                img.EndInit();
                img.Freeze();
                BankQr.Source = img;
            }
        }
        catch { }

        UpiIdText.Text = ProjectInfo.UpiId;
        try
        {
            using var generator = new QRCoder.QRCodeGenerator();
            using var data = generator.CreateQrCode(ProjectInfo.UpiPayload, QRCoder.QRCodeGenerator.ECCLevel.M);
            var png = new QRCoder.PngByteQRCode(data).GetGraphic(10, new byte[] { 0, 0, 0, 255 }, new byte[] { 255, 255, 255, 255 }, drawQuietZones: true);
            var img = new System.Windows.Media.Imaging.BitmapImage();
            img.BeginInit();
            img.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
            img.StreamSource = new MemoryStream(png);
            img.EndInit();
            img.Freeze();
            UpiQr.Source = img;
        }
        catch { }
    }

    /// <summary>Fills the Support page the first time it is opened: the funding links and the contributors, both from GitHub.</summary>
    private async Task LoadSupportAsync()
    {
        if (_supportLoaded) return;
        _supportLoaded = true;
        ShowQrCodes();
        SupportStatus.Text = L.Get("Loading");
        ContributorsStatus.Text = L.Get("Loading");

        try
        {
            var links = await ProjectInfo.GetFundingAsync();
            SupportLinks.Children.Clear();
            bool first = true;
            foreach (var link in links)
            {
                var b = new Button { Content = first ? "♥  " + link.Title : link.Title, Margin = new Thickness(0, 0, 8, 8), Tag = link.Url };
                b.Style = (Style)FindResource(first ? "AccentButton" : "FlatButton");
                b.Click += SupportLink_Click;
                SupportLinks.Children.Add(b);
                first = false;
            }
            SupportStatus.Text = "";
        }
        catch { SupportStatus.Text = L.Pick("Couldn't load the support links. Check your connection and reopen this page.", "Không thể tải liên kết ủng hộ. Hãy kiểm tra kết nối mạng."); _supportLoaded = false; }

        try
        {
            var people = await ProjectInfo.GetContributorsAsync();
            ContributorsPanel.Children.Clear();
            foreach (var c in people) ContributorsPanel.Children.Add(MakeContributorTile(c));
            ContributorsStatus.Text = people.Count == 0 ? L.Pick("No contributors to show yet. Be the first!", "Chưa có người đóng góp nào.") : "";
        }
        catch { ContributorsStatus.Text = L.Pick("Couldn't load the contributors. Check your connection and reopen this page.", "Không thể tải danh sách người đóng góp. Hãy kiểm tra kết nối mạng."); _supportLoaded = false; }
    }

    private FrameworkElement MakeContributorTile(Contributor c)
    {
        var photo = new ImageBrush { Stretch = Stretch.UniformToFill };
        var avatar = new System.Windows.Shapes.Ellipse { Width = 56, Height = 56, Fill = photo, HorizontalAlignment = HorizontalAlignment.Center };
        avatar.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "Brush.Separator");
        avatar.StrokeThickness = 1;

        var name = new TextBlock { Text = c.Login, FontWeight = FontWeights.SemiBold, FontSize = 12.5, TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 8, 0, 0) };
        var count = new TextBlock { Text = L.Pick(c.Contributions == 1 ? "1 contribution" : c.Contributions + " contributions", c.Contributions + " đóng góp"), Style = (Style)FindResource("Hint"), TextAlignment = TextAlignment.Center, FontSize = 11 };

        var stack = new StackPanel();
        stack.Children.Add(avatar); stack.Children.Add(name); stack.Children.Add(count);
        var tile = new Border { Width = 132, Padding = new Thickness(6, 10, 6, 10), Margin = new Thickness(0, 0, 6, 6), CornerRadius = new CornerRadius(10), Background = Brushes.Transparent, Cursor = System.Windows.Input.Cursors.Hand, Child = stack, ToolTip = c.ProfileUrl };
        tile.MouseEnter += (_, _) => tile.SetResourceReference(Border.BackgroundProperty, "Brush.Hover");
        tile.MouseLeave += (_, _) => tile.Background = Brushes.Transparent;
        tile.MouseLeftButtonUp += (_, _) =>
        {
            if (Uri.TryCreate(c.ProfileUrl, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps) Core.Launch.Open(u.AbsoluteUri);
        };

        _ = LoadAvatarAsync(c, photo);
        return tile;
    }

    private static async Task LoadAvatarAsync(Contributor c, ImageBrush target)
    {
        var bytes = await ProjectInfo.GetAvatarAsync(c);
        if (bytes == null) return;
        try
        {
            var img = new System.Windows.Media.Imaging.BitmapImage();
            img.BeginInit();
            img.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
            img.StreamSource = new MemoryStream(bytes);
            img.EndInit();
            img.Freeze();
            target.ImageSource = img;
        }
        catch { }
    }

    // ---------- terminal shortcuts ----------
    private void BuildTerminalKeys()
    {
        TerminalKeysList.Children.Clear();
        foreach (var def in Terminal.TerminalKeys.All)
        {
            if (TerminalKeysList.Children.Count > 0) TerminalKeysList.Children.Add(new Separator());
            string id = def.Id;
            string keys = Terminal.TerminalKeys.Get(id);

            var label = new TextBlock { Text = L.TerminalKeyTitle(def.Id, def.Title), VerticalAlignment = VerticalAlignment.Center };
            var chip = new Border
            {
                CornerRadius = new CornerRadius(6), Padding = new Thickness(8, 3, 8, 3), MinWidth = 130, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = keys, FontFamily = new FontFamily("Cascadia Mono, Consolas"), FontSize = 12.5, HorizontalAlignment = HorizontalAlignment.Center },
            };
            chip.SetResourceReference(Border.BackgroundProperty, "Brush.Hover");
            Grid.SetColumn(chip, 1);
            var change = new Button { Content = L.Get("ChangeEllipsis"), Style = (Style)FindResource("FlatButton") };
            change.Click += (_, _) => ChangeTerminalKey(def);
            Grid.SetColumn(change, 2);

            var row = new Grid { Margin = new Thickness(0, 4, 0, 4) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.Children.Add(label); row.Children.Add(chip); row.Children.Add(change);
            TerminalKeysList.Children.Add(row);
        }
    }

    /// <summary>Fills a corner's list: the actions, the recorded shortcut if there is one, and "Custom Shortcut…" to record a new one.</summary>
    private void FillHotCorner(ComboBox box, string value)
    {
        bool wasLoading = _loading;
        _loading = true;   // rebuilding the list must not count as a choice
        box.Items.Clear();
        bool custom = Shell.Features.IsKeys(value);
        string sel = Shell.Features.HotCornerActions.Contains(value) ? value : custom ? value : "None";
        foreach (var a in Shell.Features.HotCornerActions)
        {
            var item = new ComboBoxItem { Tag = a, Content = L.HotCornerLabel(a) };
            box.Items.Add(item);
            if (a == sel) box.SelectedItem = item;
        }
        if (custom)
        {
            var current = new ComboBoxItem { Tag = value, Content = Loc.F("Shortcut: {0}", value[Shell.Features.KeysPrefix.Length..]) };
            box.Items.Add(current);
            box.SelectedItem = current;
        }
        box.Items.Add(new ComboBoxItem { Tag = "custom", Content = Loc.T("Custom Shortcut…") });
        _loading = wasLoading;
    }

    private void HotCornerPicked(ComboBox box, Func<string> get, Action<string> set)
    {
        if (_loading) return;
        string tag = (box.SelectedItem as ComboBoxItem)?.Tag as string ?? "None";
        if (tag == "custom")
        {
            string now = get();
            var dialog = new KeyRecordDialog(Loc.T("Hot corner shortcut"), Shell.Features.IsKeys(now) ? now[Shell.Features.KeysPrefix.Length..] : "",
                keys => Shell.Shortcuts.IsSafe(keys) ? null : Loc.T("Add Ctrl, Alt, Shift or the Windows key (function keys can stand alone).")) { Owner = this };
            if (dialog.ShowDialog() != true) { FillHotCorner(box, now); return; }   // cancelled: keep what it was
            tag = Shell.Features.KeysPrefix + dialog.Result;
        }
        set(tag);
        FillHotCorner(box, tag);
        Changed();
    }

    private void ChangeTerminalKey(Terminal.TerminalKeys.Def def)
    {
        var title = L.TerminalKeyTitle(def.Id, def.Title);
        var dialog = new KeyRecordDialog(title, Terminal.TerminalKeys.Get(def.Id), keys =>
        {
            if (!Shell.Shortcuts.IsSafe(keys)) return L.Pick("Add Ctrl, Alt, Shift or the Windows key (function keys can stand alone).", "Hãy thêm Ctrl, Alt, Shift hoặc phím Windows (phím F có thể đứng riêng).");
            var other = Terminal.TerminalKeys.Conflict(def.Id, keys);
            return other == null ? null : L.Pick($"\"{other.Title}\" already uses these keys.", $"\"{L.TerminalKeyTitle(other.Id, other.Title)}\" đã dùng tổ hợp phím này.");
        }) { Owner = this };
        if (dialog.ShowDialog() != true) return;
        Terminal.TerminalKeys.Set(def.Id, dialog.Result);
        Changed();
        BuildTerminalKeys();
    }

    private void ResetTerminalKeys_Click(object sender, RoutedEventArgs e)
    {
        Terminal.TerminalKeys.ResetAll();
        Changed();
        BuildTerminalKeys();
    }

    private void AddShortcut_Click(object sender, RoutedEventArgs e) => EditShortcut(null);

    private void EditShortcut(Shell.ShortcutBinding existing)
    {
        var dialog = new ShortcutDialog(existing, S.Shortcuts.Where(x => x != existing)) { Owner = this };
        if (dialog.ShowDialog() != true) return;
        if (existing == null) S.Shortcuts.Add(dialog.Result);
        else { existing.Keys = dialog.Result.Keys; existing.Action = dialog.Result.Action; existing.Arg = dialog.Result.Arg; existing.Enabled = true; }
        Changed();
        BuildShortcuts();
    }

    private void ResetShortcuts_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show(this, L.Pick("Replace all your shortcuts with the defaults?", "Khôi phục tất cả phím tắt về mặc định?"), "KuryUI", MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;
        S.Shortcuts = Shell.Shortcuts.Defaults();
        Changed();
        BuildShortcuts();
    }

    // ---------- optional services ----------
    private readonly List<(OptionalServices.Def Def, CheckBox Box)> _serviceBoxes = new();

    private readonly List<(Debloat.Tweak Tweak, CheckBox Box)> _tweakBoxes = new();

    private void AddOption(Panel list, string title, string desc, bool isChecked, out CheckBox box)
    {
        if (list.Children.Count > 0) list.Children.Add(new Separator());
        box = new CheckBox { Content = title, IsChecked = isChecked };
        list.Children.Add(box);
        list.Children.Add(new TextBlock { Text = desc, Style = (Style)FindResource("Hint"), Margin = new Thickness(26, 2, 0, 0), TextWrapping = TextWrapping.Wrap });
    }

    private void BuildServices()
    {
        ServicesList.Children.Clear();
        DebloatList.Children.Clear();
        _serviceBoxes.Clear();
        _tweakBoxes.Clear();
        foreach (var d in OptionalServices.All)
        {
            if (!OptionalServices.Exists(d.Name)) continue;
            var (title, desc) = L.ServiceText(d.Name, d.Title, d.Description);
            AddOption(ServicesList, title, desc, OptionalServices.IsDisabled(d.Name), out var box);
            _serviceBoxes.Add((d, box));
        }
        foreach (var t in Debloat.All)
        {
            if (!Debloat.IsRelevant(t)) continue;
            var (title, desc) = L.DebloatText(t.Id, t.Title, t.Description);
            AddOption(DebloatList, title, desc, Debloat.IsApplied(t), out var box);
            _tweakBoxes.Add((t, box));
        }
    }

    private void ApplyServices_Click(object sender, RoutedEventArgs e)
    {
        var changes = _serviceBoxes
            .Where(x => (x.Box.IsChecked == true) != OptionalServices.IsDisabled(x.Def.Name))
            .Select(x => (x.Def.Name, x.Box.IsChecked == true)).ToList();
        var tweaks = _tweakBoxes
            .Where(x => (x.Box.IsChecked == true) != Debloat.IsApplied(x.Tweak))
            .Select(x => (x.Tweak, Apply: x.Box.IsChecked == true)).ToList();
        if (changes.Count == 0 && tweaks.Count == 0) { ServicesStatus.Text = L.Get("NothingToChange"); return; }

        // Current-user registry changes need no permission; the rest goes to one elevated helper.
        foreach (var (t, apply) in tweaks) Debloat.ApplyUserPart(t, apply);
        var admin = tweaks.Where(x => x.Tweak.NeedsAdmin).Select(x => (x.Tweak.Id, x.Apply)).ToList();
        if (changes.Count == 0 && admin.Count == 0) { BuildServices(); ServicesStatus.Text = L.Get("Done"); return; }

        ServicesStatus.Text = L.Get("WaitingAdmin");
        ApplyServices.IsEnabled = false;
        Task.Run(() => OptionalServices.ApplyElevated(changes, admin)).ContinueWith(t => Dispatcher.Invoke(() =>
        {
            ApplyServices.IsEnabled = true;
            BuildServices();
            ServicesStatus.Text = t.Result ? L.Get("AppliedRestart") : L.Get("CancelledAdmin");
        }));
    }

    private Shell.WallpaperPicker _wallpaperPicker;

    /// <summary>The wallpaper grid takes all the height the window has left.</summary>
    private void FitWallpaper()
    {
        if (_wallpaperPicker != null) _wallpaperPicker.ScrollHeight = ActualHeight - 330;
    }

    /// <summary>Up and Down (and Page Up / Page Down) scroll the page, unless the focused control needs the arrows itself.</summary>
    private void OnPageKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control) { SearchBox.Focus(); SearchBox.SelectAll(); e.Handled = true; return; }
        if (e.Key is not (Key.Up or Key.Down or Key.PageUp or Key.PageDown)) return;
        var focused = Keyboard.FocusedElement as DependencyObject;
        if (focused is ComboBox or TextBox or Slider or PasswordBox or ComboBoxItem) return;
        if (focused is ListBoxItem && !Nav.IsKeyboardFocusWithin) return;   // the pinned apps list uses the arrows to choose
        int direction = e.Key is Key.Up or Key.PageUp ? -1 : 1;
        bool page = e.Key is Key.PageUp or Key.PageDown;
        if (PageWallpaper.Visibility == Visibility.Visible && _wallpaperPicker != null)
        {
            _wallpaperPicker.ScrollBy(direction, page);   // the wallpaper grid scrolls inside the page
            e.Handled = true;
            return;
        }
        double step = e.Key is Key.PageUp or Key.PageDown ? PageScroll.ViewportHeight * 0.9 : 64;
        if (e.Key is Key.Up or Key.PageUp) step = -step;
        PageScroll.ScrollToVerticalOffset(PageScroll.VerticalOffset + step);
        e.Handled = true;
    }

    /// <summary>The hot corners picture is your own desktop wallpaper, like a small screen.</summary>
    private void ShowWallpaperInHotCorners()
    {
        var image = Shell.DesktopWallpaper.Load(480);
        if (image != null) HotScreen.Background = new ImageBrush(image) { Stretch = Stretch.UniformToFill };
        else HotScreen.SetResourceReference(Border.BackgroundProperty, "Brush.Accent");
    }

    /// <summary>Switches to the page with this tag ("General", "Desktop"...); an unknown tag leaves the page as it is.</summary>
    public void ShowPage(string tag)
    {
        foreach (var item in Nav.Items.OfType<ListBoxItem>())
            if (item.Tag as string == tag) { Nav.SelectedItem = item; return; }
    }

    /// <summary>Liquid Glass: the window, sidebar and cards let the wallpaper through; other themes keep them solid.</summary>
    private void ApplyGlassLook()
    {
        if (ThemeManager.IsLiquidGlass)
        {
            Root.Background = null;
            Sidebar.SetResourceReference(Border.BackgroundProperty, "Brush.GlassCard");
            Resources["Brush.Card"] = Application.Current.FindResource("Brush.GlassCard");   // the Card style looks this up here first
        }
        else
        {
            Root.SetResourceReference(Panel.BackgroundProperty, "Brush.Window");
            Sidebar.SetResourceReference(Border.BackgroundProperty, "Brush.Sidebar");
            Resources.Remove("Brush.Card");
        }
    }

    // ---------- sidebar ----------
    /// <summary>The pages in the sidebar: tag, icon glyph, icon colour, then a thin gap before the next group when Gap is true.</summary>
    private static readonly (string Tag, string Glyph, string Color, bool Gap)[] NavPages =
    {
        ("General", "\uE713", "#8E8E93", true),
        ("MenuBar", "\uE700", "#0A84FF", false),
        ("Dock", "\uE8A9", "#5E5CE6", false),
        ("Desktop", "\uE7F4", "#30B0C7", false),
        ("Wallpaper", "\uEB9F", "#FF375F", false),
        ("Launcher", "\uE721", "#64D2FF", true),
        ("Shortcuts", "\uE765", "#636366", false),
        ("Performance", "\uE945", "#FF9F0A", true),
        ("Support", "\uEB51", "#FF453A", false),
        ("About", "\uE946", "#8E8E93", false),
    };

    private (string Tag, FrameworkElement Page)[] Pages() => new (string, FrameworkElement)[]
    {
        ("General", PageGeneral), ("MenuBar", PageMenuBar), ("Dock", PageDock), ("Desktop", PageDesktop), ("Wallpaper", PageWallpaper),
        ("Launcher", PageLauncher), ("Shortcuts", PageShortcuts), ("Performance", PagePerformance), ("Support", PageSupport), ("About", PageAbout),
    };

    private static Border IconTile(string glyph, string color, double size, double font) => new()
    {
        Width = size, Height = size, CornerRadius = new CornerRadius(size * 0.25),
        Background = new LinearGradientBrush(
            Lighten((Color)ColorConverter.ConvertFromString(color), 0.18), (Color)ColorConverter.ConvertFromString(color), 90),
        Child = new TextBlock { Text = glyph, FontSize = font, Foreground = Brushes.White, Style = (Style)Application.Current.FindResource("Icon") },
    };

    private static Color Lighten(Color c, double t) =>
        Color.FromRgb((byte)(c.R + (255 - c.R) * t), (byte)(c.G + (255 - c.G) * t), (byte)(c.B + (255 - c.B) * t));

    /// <summary>Fills the sidebar (again after a language change), keeping the page that is open.</summary>
    private void BuildNav()
    {
        string selected = (Nav.SelectedItem as ListBoxItem)?.Tag as string;
        Nav.Items.Clear();
        foreach (var (tag, glyph, color, gap) in NavPages)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(IconTile(glyph, color, 24, 13));
            row.Children.Add(new TextBlock { Text = L.Get("Nav" + tag), Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, FontSize = 13 });
            Nav.Items.Add(new ListBoxItem { Tag = tag, Content = row, Margin = new Thickness(0, 0, 0, gap ? 10 : 0) });
        }
        if (selected != null) ShowPage(selected);
        if (SearchBox.Text.Length > 0) ApplySearch();
    }

    private void UpdateHeader(string tag)
    {
        var page = NavPages.FirstOrDefault(p => p.Tag == tag);
        if (page.Tag == null) return;
        var c = (Color)ColorConverter.ConvertFromString(page.Color);
        HeaderIcon.Background = new LinearGradientBrush(Lighten(c, 0.18), c, 90);
        HeaderGlyph.Text = page.Glyph;
        HeaderTitle.Text = L.Get("Nav" + tag);
        HeaderDesc.Text = L.Get("Nav" + tag + "Desc");
    }

    /// <summary>The page title now sits in the header: hide the copy at the top of each page.</summary>
    private void HideInlinePageTitles()
    {
        var title = (Style)FindResource("SectionTitle");
        foreach (var (_, page) in Pages())
            if (page is Panel panel && panel.Children.Count > 0 && panel.Children[0] is TextBlock t && t.Style == title)
                t.Visibility = Visibility.Collapsed;
    }

    // ---------- search: filters the sidebar and finds the setting on the page ----------
    private int _matchIndex;
    private DispatcherTimer _revealDebounce;

    private static string Fold(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        var sb = new System.Text.StringBuilder(s.Length);
        foreach (char ch in s.Normalize(System.Text.NormalizationForm.FormD))
            if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(ch) != System.Globalization.UnicodeCategory.NonSpacingMark)
                sb.Append(ch is 'đ' or 'Đ' ? 'd' : char.ToLowerInvariant(ch));
        return sb.ToString();
    }

    /// <summary>Switches, labels and buttons on a page whose text contains the query, in page order.</summary>
    private static List<FrameworkElement> Matches(DependencyObject root, string q)
    {
        var found = new List<FrameworkElement>();
        void Walk(DependencyObject d)
        {
            if (d is FrameworkElement { Visibility: Visibility.Collapsed } fe && fe is not Panel) return;
            string text = d switch
            {
                CheckBox cb => cb.Content as string,
                Button b => b.Content as string,
                TextBlock tb => tb.Text,
                _ => null,
            };
            if (text != null && Fold(text).Contains(q)) { found.Add((FrameworkElement)d); if (d is CheckBox or Button) return; }
            foreach (var child in LogicalTreeHelper.GetChildren(d).OfType<DependencyObject>()) Walk(child);
        }
        Walk(root);
        return found;
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        bool empty = SearchBox.Text.Length == 0;
        SearchPlaceholder.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        SearchClear.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
        _matchIndex = 0;
        ApplySearch();
        // A short pause in typing scrolls to the first matching setting.
        _revealDebounce ??= new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _revealDebounce.Tick -= RevealAfterPause;
        _revealDebounce.Tick += RevealAfterPause;
        _revealDebounce.Stop();
        if (!empty) _revealDebounce.Start();
    }

    private void RevealAfterPause(object sender, EventArgs e) { _revealDebounce.Stop(); RevealMatch(next: false); }

    private void ApplySearch()
    {
        string q = Fold(SearchBox.Text.Trim());
        var pages = Pages().ToDictionary(p => p.Tag, p => p.Page);
        ListBoxItem firstVisible = null;
        foreach (var item in Nav.Items.OfType<ListBoxItem>())
        {
            string tag = (string)item.Tag;
            bool show = q.Length == 0 || Fold(L.Get("Nav" + tag)).Contains(q) || Matches(pages[tag], q).Count > 0;
            item.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            if (show) firstVisible ??= item;
        }
        SearchEmpty.Visibility = firstVisible == null ? Visibility.Visible : Visibility.Collapsed;
        if (firstVisible != null && (Nav.SelectedItem as ListBoxItem)?.Visibility != Visibility.Visible) Nav.SelectedItem = firstVisible;
    }

    /// <summary>Enter: scrolls to the next setting on this page that matches, and makes it blink so it is easy to spot.</summary>
    private void RevealMatch(bool next)
    {
        string q = Fold(SearchBox.Text.Trim());
        if (q.Length == 0) return;
        string tag = (Nav.SelectedItem as ListBoxItem)?.Tag as string;
        var page = Pages().FirstOrDefault(p => p.Tag == tag).Page;
        if (page == null) return;
        var found = Matches(page, q);
        if (found.Count == 0) return;
        if (next) _matchIndex++;
        var el = found[((_matchIndex % found.Count) + found.Count) % found.Count];
        el.BringIntoView();
        var blink = new System.Windows.Media.Animation.DoubleAnimation(0.2, 1, TimeSpan.FromMilliseconds(380)) { RepeatBehavior = new System.Windows.Media.Animation.RepeatBehavior(3) };
        el.BeginAnimation(OpacityProperty, blink);
    }

    private void SearchBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { RevealMatch(next: true); e.Handled = true; }
        else if (e.Key == Key.Escape && SearchBox.Text.Length > 0) { SearchBox.Clear(); e.Handled = true; }
    }

    private void SearchClear_Click(object sender, RoutedEventArgs e) { SearchBox.Clear(); SearchBox.Focus(); }

    private void Nav_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        string tag = (Nav.SelectedItem as ListBoxItem)?.Tag as string ?? "General";
        foreach (var (name, page) in Pages())
            page.Visibility = name == tag ? Visibility.Visible : Visibility.Collapsed;
        UpdateHeader(tag);
        PageScroll.ScrollToTop();
        if (SearchBox.Text.Trim().Length > 0) { _matchIndex = 0; Dispatcher.BeginInvoke(() => RevealMatch(next: false), DispatcherPriority.Loaded); }
        if (tag == "Wallpaper" && WallpaperHost.Child == null)
        {
            WallpaperHost.Child = _wallpaperPicker = new Shell.WallpaperPicker(420);
            FitWallpaper();
        }
        if (tag == "Support") _ = LoadSupportAsync();
        if (tag == "About") _ = LoadOtherAppsAsync();
    }

    // ---------- pinned apps ----------
    public void ReloadPins()
    {
        var selected = (PinnedList.SelectedItem as PinRow)?.Pin;
        _pins.Clear();
        foreach (var p in S.PinnedApps)
        {
            var row = new PinRow { Pin = p };
            _pins.Add(row);
            ShellIcons.GetAsync(AppCatalog.Instance.IconFor(p.Target), 48).ContinueWith(t => row.Icon = t.Result,
                TaskScheduler.FromCurrentSynchronizationContext());
            if (p == selected) PinnedList.SelectedItem = row;
        }
    }

    private void PinsChanged()
    {
        SettingsStore.Save();
        ReloadPins();
    }

    private void MovePin(int delta)
    {
        if (PinnedList.SelectedItem is not PinRow row) return;
        int i = S.PinnedApps.IndexOf(row.Pin), j = i + delta;
        if (i < 0 || j < 0 || j >= S.PinnedApps.Count) return;
        (S.PinnedApps[i], S.PinnedApps[j]) = (S.PinnedApps[j], S.PinnedApps[i]);
        PinsChanged();
    }

    private void PinUp_Click(object sender, RoutedEventArgs e) => MovePin(-1);
    private void PinDown_Click(object sender, RoutedEventArgs e) => MovePin(1);

    private void PinRemove_Click(object sender, RoutedEventArgs e)
    {
        if (PinnedList.SelectedItem is not PinRow row) return;
        S.PinnedApps.Remove(row.Pin);
        PinsChanged();
    }

    private void PinBrowse_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = L.Pick("Add a program to the Dock", "Thêm chương trình vào Dock"),
            Filter = L.Pick("Programs and shortcuts|*.exe;*.lnk;*.appref-ms;*.bat;*.cmd|All files|*.*", "Chương trình và lối tắt|*.exe;*.lnk;*.appref-ms;*.bat;*.cmd|Tất cả tệp|*.*"),
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
        };
        if (dlg.ShowDialog(this) != true) return;
        string path = dlg.FileName;
        string name = Path.GetFileNameWithoutExtension(path);
        try
        {
            var vi = System.Diagnostics.FileVersionInfo.GetVersionInfo(path);
            if (!string.IsNullOrWhiteSpace(vi.FileDescription)) name = vi.FileDescription.Trim();
        }
        catch { }
        S.PinnedApps.Add(new PinnedApp
        {
            Name = name, Target = path,
            ExePath = path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? path : null,
        });
        PinsChanged();
    }

    private void PinAdd_Click(object sender, RoutedEventArgs e)
    {
        var entry = AllApps.SelectedItem as AppEntry
                    ?? AppCatalog.Instance.Apps.FirstOrDefault(a => a.Name.Equals(AllApps.Text, StringComparison.CurrentCultureIgnoreCase));
        if (entry == null) return;
        if (S.PinnedApps.Any(p => p.Target.Equals(entry.Target, StringComparison.OrdinalIgnoreCase)
            || (entry.ExePath != null && string.Equals(p.ExePath, entry.ExePath, StringComparison.OrdinalIgnoreCase)))) return;
        S.PinnedApps.Add(new PinnedApp { Name = entry.Name, Target = entry.Target, ExePath = entry.ExePath });
        PinsChanged();
    }

    private void PinSyncTaskbar_Click(object sender, RoutedEventArgs e)
    {
        var taskbar = TaskbarPins.Load();
        if (taskbar.Count == 0)
        {
            MessageBox.Show(this,
                L.Pick("No pinned apps were found on your Windows Taskbar.", "Không tìm thấy ứng dụng nào đang ghim trên Taskbar Windows."),
                L.Pick("Sync from Taskbar", "Đồng bộ từ Taskbar"),
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        S.PinnedApps = taskbar;
        S.DockTaskbarPinsApplied = true;
        PinsChanged();
    }

    private void PinReset_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show(this,
                L.Pick("Replace the apps in the Dock with your Windows Taskbar pins (or default set)?", "Đặt lại danh sách ứng dụng Dock theo các app đang ghim trên Taskbar Windows?"),
                L.Pick("Reset Dock", "Đặt lại Dock"),
                MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;
        S.PinnedApps = null;
        S.DockTaskbarPinsApplied = false;
        SettingsStore.Save(raiseEvent: false);
        SettingsStore.Load(); // recreates from Windows Taskbar or falls back to defaults
        SettingsStore.Save();
        ReloadPins();
    }

    // ---------- about ----------
    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        Directory.CreateDirectory(SettingsStore.Folder);
        Launch.Open(SettingsStore.Folder);
    }

    private void Tour_Click(object sender, RoutedEventArgs e) => App.Instance.ShowOnboarding();

    private void MacIconsKey_Click(object sender, RoutedEventArgs e) => Launch.Open(MacIcons.SiteUrl);

    private void MacIconsReset_Click(object sender, RoutedEventArgs e)
    {
        S.IconStyle = IconStyles.Original;
        S.IconStyleOverrides = new();
        S.MacIconOverrides = new();
        _loading = true;
        if (IconStyleBox.ItemsSource is IEnumerable<ChoiceItem> items)
            IconStyleBox.SelectedItem = items.FirstOrDefault(i => i.Value == IconStyles.Original);
        _loading = false;
        IconStyleStatus.Text = "";
        Native.ShellIcons.InvalidateAll();
        SettingsStore.Save(raiseEvent: false);
        MacIcons.RaiseChanged();
    }

    /// <summary>Dock icons are read again so a changed pick (or turning the feature off) shows at once.</summary>
    private void RefreshMacIcons()
    {
        foreach (var k in (S.MacIconOverrides ?? new()).Keys.ToList()) Native.ShellIcons.Invalidate(k);
        Changed();
        MacIcons.RaiseChanged();
    }

    private void Privacy_Click(object sender, RoutedEventArgs e) => Launch.Open(ProjectInfo.RepoUrl + "/blob/main/PRIVACY.md");

    private void Quit_Click(object sender, RoutedEventArgs e) => App.Instance.Quit();
}
