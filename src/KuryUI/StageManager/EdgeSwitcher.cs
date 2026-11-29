using KuryUI.Core;
using KuryUI.Native;
using Forms = System.Windows.Forms;

namespace KuryUI.StageManager;

/// <summary>
/// Left-edge quick window switcher (independent of Stage Manager):
/// hover the pointer against the left edge of the screen to reveal 3D tilted previews of open windows
/// and switch between them with one click, without minimizing or hiding any other windows.
/// Automatically yields while full Stage Manager is active.
/// </summary>
public sealed class EdgeSwitcher : IWindowStripSource
{
    public static EdgeSwitcher Instance { get; } = new();

    private StageStripWindow _strip;
    private bool _running;
    private IntPtr _lastForeground;

    public bool AutoShowWhenFree => false;
    public event Action StripChanged;

    private static WindowTracker Tracker => WindowTracker.Instance;

    public void SyncState()
    {
        bool shouldRun = SettingsStore.Current.LeftEdgeSwitcher && !StageManager.Instance.Enabled;
        if (shouldRun == _running) return;
        if (shouldRun) Start();
        else Stop();
        StripChanged?.Invoke();
    }

    private void Start()
    {
        if (_running) return;
        _running = true;
        _lastForeground = Tracker.ForegroundWindow;
        Tracker.ForegroundChanged += OnForegroundChanged;
        Tracker.AppsChanged += OnAppsChanged;
        _strip = new StageStripWindow(this);
        _strip.Show();
    }

    public void Stop()
    {
        if (!_running) return;
        _running = false;
        Tracker.ForegroundChanged -= OnForegroundChanged;
        Tracker.AppsChanged -= OnAppsChanged;
        _strip?.Close();
        _strip = null;
        if (!StageManager.Instance.Enabled) WindowSnapshots.Clear();
    }

    private void OnForegroundChanged()
    {
        if (_lastForeground != IntPtr.Zero && _lastForeground != Tracker.ForegroundWindow
            && Win32.IsWindow(_lastForeground) && Tracker.IsStageWindow(_lastForeground))
            WindowSnapshots.Capture(_lastForeground);
        _lastForeground = Tracker.ForegroundWindow;
        StripChanged?.Invoke();
    }

    private void OnAppsChanged()
    {
        WindowSnapshots.PruneDead();
        StripChanged?.Invoke();
    }

    public IReadOnlyList<(RunningApp App, AppWindow Window)> GetStripWindows(Forms.Screen screen)
    {
        var apps = Tracker.Apps.OrderBy(a => a.ZOrder).ToList();
        var fg = Tracker.ForegroundWindow;
        var list = new List<(RunningApp, AppWindow)>();
        (RunningApp App, AppWindow Window)? activeItem = null;

        foreach (var app in apps)
        {
            foreach (var w in app.Windows)
            {
                if (!Tracker.IsStageWindow(w.Hwnd)) continue;
                if (!w.Minimized && !Win32.IsOnMonitor(w.Hwnd, screen)) continue;
                if (w.Hwnd == fg) { activeItem = (app, w); continue; }
                list.Add((app, w));
            }
        }

        // If only one window is open on this screen, include it so hovering the edge isn't unexpectedly empty.
        if (list.Count == 0 && activeItem != null)
            list.Add(activeItem.Value);

        return list;
    }

    public System.Windows.Media.ImageSource Snapshot(IntPtr hwnd) => WindowSnapshots.Get(hwnd);

    public void TakeSnapshot(IntPtr hwnd) => WindowSnapshots.Capture(hwnd);

    public void Bring(RunningApp app, AppWindow window)
    {
        if (window == null || !Win32.IsWindow(window.Hwnd)) return;
        if (Win32.IsIconic(window.Hwnd)) Win32.ShowWindow(window.Hwnd, Win32.SW_RESTORE);
        Win32.ActivateWindow(window.Hwnd);
    }
}
