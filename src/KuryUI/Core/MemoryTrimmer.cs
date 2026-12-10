using System.Runtime;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using KuryUI.Native;
using KuryUI.StageManager;

namespace KuryUI.Core;

/// <summary>
/// Debounced idle memory trimmer: prunes weak caches and lets the GC and OS reclaim cold
/// startup or post-popup pages without stalling the UI thread.
/// </summary>
internal static class MemoryTrimmer
{
    private static DispatcherTimer _timer;
    private static bool _collectPending;
    private static int _running;
    private static DispatcherTimer _periodic;

    /// <summary>Trims a little after start-up, then every few minutes while KuryUI sits in the background.</summary>
    public static void Start()
    {
        if (_periodic != null) return;
        _periodic = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(45) };
        _periodic.Tick += (_, _) =>
        {
            TrimAsync();
            _periodic.Interval = TimeSpan.FromMinutes(5);
        };
        _periodic.Start();
    }

    /// <summary>Schedules a non-blocking idle trim after <paramref name="delayMs"/>.</summary>
    public static void TrimSoon(int delayMs = 2000, bool collect = true)
    {
        var disp = Application.Current?.Dispatcher;
        if (disp == null || disp.HasShutdownStarted) return;
        disp.BeginInvoke(() =>
        {
            _collectPending |= collect;
            if (_timer == null)
            {
                _timer = new DispatcherTimer(DispatcherPriority.ApplicationIdle, disp);
                _timer.Tick += (_, _) =>
                {
                    _timer.Stop();
                    bool doCollect = _collectPending;
                    _collectPending = false;
                    TrimAsync(doCollect);
                };
            }
            _timer.Stop();
            _timer.Interval = TimeSpan.FromMilliseconds(Math.Max(250, delayMs));
            _timer.Start();
        });
    }

    public static void TrimAsync(bool collect = true)
    {
        if (Interlocked.Exchange(ref _running, 1) == 1) return;
        _ = Task.Run(() =>
        {
            try
            {
                WindowSnapshots.PruneDead();
                ShellIcons.TrimWeak();
                if (collect)
                {
                    GC.Collect();
                    GC.WaitForPendingFinalizers();
                    GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
                    GC.Collect();
                }
                Win32.EmptyWorkingSet(Win32.GetCurrentProcess());
            }
            catch { }
            finally { Interlocked.Exchange(ref _running, 0); }
        });
    }
}
