using System.Diagnostics;
using System.IO;
using KuryUI.Core;
using KuryUI.Dock;
using KuryUI.Native;
using Xunit;

namespace KuryUI.Tests;

public sealed class DockFixesTests
{
    private static (Process Proc, IntPtr Hwnd) SpawnTestWindowProcess(string title, string mode, int width = 320, int height = 240)
    {
        string readyFile = Path.Combine(Path.GetTempPath(), $"kuryui-test-{Guid.NewGuid():N}.txt");
        string script = $@"
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
[System.Windows.Forms.Application]::EnableVisualStyles()
$f = New-Object System.Windows.Forms.Form
$f.Text = '{title}'
$f.FormBorderStyle = if ('{mode}' -eq 'tiny_1x1') {{ 'None' }} else {{ 'Sizable' }}
$f.Width = {width}
$f.Height = {height}
$f.StartPosition = 'Manual'
$f.Location = New-Object System.Drawing.Point(120, 120)
$f.ShowInTaskbar = $true
if ('{mode}' -eq 'hide_on_close') {{
    $f.add_FormClosing({{
        param($s, $e)
        $e.Cancel = $true
        $f.Hide()
    }})
}} elseif ('{mode}' -eq 'modal_on_close') {{
    $f.add_FormClosing({{
        param($s, $e)
        $e.Cancel = $true
        [void][System.Windows.Forms.MessageBox]::Show($f, 'Save changes?', 'Confirm', [System.Windows.Forms.MessageBoxButtons]::YesNo)
    }})
}} elseif ('{mode}' -eq 'tiny_1x1') {{
    $f.MinimumSize = New-Object System.Drawing.Size(1, 1)
    $f.Size = New-Object System.Drawing.Size(1, 1)
}}
$f.add_Shown({{
    [System.IO.File]::WriteAllText('{readyFile.Replace("'", "''")}', $f.Handle.ToString())
}})
[System.Windows.Forms.Application]::Run($f)
";
        var encoded = Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(script));
        var proc = Process.Start(new ProcessStartInfo("powershell.exe", $"-NoProfile -STA -WindowStyle Hidden -EncodedCommand {encoded}")
        {
            CreateNoWindow = true,
            UseShellExecute = false,
        })!;

        IntPtr hwnd = IntPtr.Zero;
        var deadline = DateTime.UtcNow.AddSeconds(12);
        while (DateTime.UtcNow < deadline && !proc.HasExited)
        {
            if (File.Exists(readyFile))
            {
                string txt = File.ReadAllText(readyFile).Trim();
                if (long.TryParse(txt, out long h) && h != 0)
                {
                    hwnd = new IntPtr(h);
                    break;
                }
            }
            Thread.Sleep(50);
        }
        try { File.Delete(readyFile); } catch { }
        Assert.True(hwnd != IntPtr.Zero && Win32.IsWindow(hwnd), $"Test window failed to open (mode={mode})");
        return (proc, hwnd);
    }

    private static void CleanupProc(Process p)
    {
        try
        {
            if (p != null && !p.HasExited) p.Kill(entireProcessTree: true);
        }
        catch { }
        finally { p?.Dispose(); }
    }

    [Fact]
    public async Task QuitAppAsync_StopsAppThatHidesToTrayOnWmClose()
    {
        var (proc, hwnd) = SpawnTestWindowProcess("KuryUITrayRepro", "hide_on_close");
        try
        {
            string exe = Win32.GetProcessPath((uint)proc.Id);
            var app = new RunningApp { Key = "test-tray:" + proc.Id, ExePath = exe, Name = "TrayTest" };
            app.Windows.Add(new AppWindow { Hwnd = hwnd, Pid = (uint)proc.Id, Title = "KuryUITrayRepro" });

            await WindowTracker.QuitAppAsync(app);

            Assert.True(proc.WaitForExit(1800), "App that hides to tray on WM_CLOSE must exit when Quit is clicked.");
        }
        finally { CleanupProc(proc); }
    }

    [Fact]
    public async Task QuitAppAsync_ClosesNormalAppCleanly()
    {
        var (proc, hwnd) = SpawnTestWindowProcess("KuryUINormalClose", "normal");
        try
        {
            string exe = Win32.GetProcessPath((uint)proc.Id);
            var app = new RunningApp { Key = "test-normal:" + proc.Id, ExePath = exe, Name = "NormalTest" };
            app.Windows.Add(new AppWindow { Hwnd = hwnd, Pid = (uint)proc.Id, Title = "KuryUINormalClose" });

            await WindowTracker.QuitAppAsync(app);

            Assert.True(proc.WaitForExit(1800), "Normal app should close cleanly on Quit.");
        }
        finally { CleanupProc(proc); }
    }

    [Fact]
    public async Task QuitAppAsync_PreservesAppWhenOwnedModalSaveDialogAppears()
    {
        var (proc, hwnd) = SpawnTestWindowProcess("KuryUIModalPrompt", "modal_on_close");
        try
        {
            string exe = Win32.GetProcessPath((uint)proc.Id);
            var app = new RunningApp { Key = "test-modal:" + proc.Id, ExePath = exe, Name = "ModalTest" };
            app.Windows.Add(new AppWindow { Hwnd = hwnd, Pid = (uint)proc.Id, Title = "KuryUIModalPrompt" });

            await WindowTracker.QuitAppAsync(app);
            await Task.Delay(300);

            Assert.False(proc.HasExited, "App showing an owned modal Save/Confirm dialog must NOT be force-killed.");
        }
        finally { CleanupProc(proc); }
    }

    [Fact]
    public void Refresh_IgnoresTinyOneByOnePhantomHelperWindow()
    {
        var (proc, hwnd) = SpawnTestWindowProcess("KuryUIPhantom1x1", "tiny_1x1", 1, 1);
        try
        {
            Win32.SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 1, 1, Win32.SWP_NOMOVE | Win32.SWP_NOZORDER | Win32.SWP_NOACTIVATE);
            Assert.False(WindowTracker.Instance.IsAppWindow(hwnd, out _), "1x1 phantom helper windows must not appear as Dock app windows.");
        }
        finally { CleanupProc(proc); }
    }

    private static int ZOrderOf(IntPtr target)
    {
        int idx = 0, found = int.MaxValue;
        Win32.EnumWindows((h, _) =>
        {
            if (h == target) { found = idx; return false; }
            idx++;
            return true;
        }, IntPtr.Zero);
        return found;
    }

    [Fact]
    public void ActivateWindow_RestoresAndBringsMinimizedWindowBehindOtherToFront()
    {
        var (procA, hwndA) = SpawnTestWindowProcess("KuryUIWinA", "normal");
        var (procB, hwndB) = SpawnTestWindowProcess("KuryUIWinB", "normal");
        try
        {
            Win32.ShowWindow(hwndA, Win32.SW_MINIMIZE);
            Win32.ActivateWindow(hwndB);
            Thread.Sleep(150);

            Win32.ActivateWindow(hwndA);
            Thread.Sleep(200);

            Assert.False(Win32.IsIconic(hwndA), "Minimized window must be restored on ActivateWindow.");
            Assert.True(Win32.IsWindowVisible(hwndA), "Window must be visible on ActivateWindow.");
            Assert.True(ZOrderOf(hwndA) < ZOrderOf(hwndB), "Activated window must be raised above other windows in Z-order.");
            IntPtr fg = Win32.GetForegroundWindow();
            if (fg != IntPtr.Zero) Assert.Equal(hwndA, fg);
        }
        finally
        {
            CleanupProc(procA);
            CleanupProc(procB);
        }
    }

    [Fact]
    public void DecideClick_EdgeCases_AlwaysActivatesInactiveAppsEvenWithMultipleWindows()
    {
        Assert.Equal(DockClickAction.Activate, DockWindow.DecideClick(liveWindowCount: 2, isActuallyForeground: false, hasBackgroundTarget: false));
        Assert.Equal(DockClickAction.Activate, DockWindow.DecideClick(liveWindowCount: 1, isActuallyForeground: false, hasBackgroundTarget: false));
        Assert.Equal(DockClickAction.ShowPreview, DockWindow.DecideClick(liveWindowCount: 2, isActuallyForeground: true, hasBackgroundTarget: false));
        Assert.Equal(DockClickAction.Minimize, DockWindow.DecideClick(liveWindowCount: 1, isActuallyForeground: true, hasBackgroundTarget: false));
        Assert.Equal(DockClickAction.Launch, DockWindow.DecideClick(liveWindowCount: 0, isActuallyForeground: true, hasBackgroundTarget: true));
    }

    [Fact]
    public void CanQuitItem_AllowsBackgroundTrayAndLiveAppsOnly()
    {
        Assert.True(DockWindow.CanQuitItem(hasLiveWindows: false, isBackground: true));
        Assert.True(DockWindow.CanQuitItem(hasLiveWindows: true, isBackground: false));
        Assert.False(DockWindow.CanQuitItem(hasLiveWindows: false, isBackground: false));
    }
}
