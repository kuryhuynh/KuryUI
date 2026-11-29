using System.Diagnostics;
using System.IO;
using System.Windows;
using KuryUI.Native;

namespace KuryUI.Core;

/// <summary>Helpers to start apps, open URIs and perform power actions.</summary>
public static class Launch
{
    public static void Open(string target, string args = null)
    {
        if (string.IsNullOrWhiteSpace(target)) return;
        try
        {
            if (target.StartsWith("shell:", StringComparison.OrdinalIgnoreCase))
            {
                Process.Start(new ProcessStartInfo("explorer.exe", "\"" + target + "\"") { UseShellExecute = true });
                return;
            }
            var psi = new ProcessStartInfo(target) { UseShellExecute = true };
            if (!string.IsNullOrEmpty(args)) psi.Arguments = args;
            if (File.Exists(target)) psi.WorkingDirectory = Path.GetDirectoryName(target);
            Process.Start(psi);
        }
        catch (Exception ex)
        {
            MessageBox.Show(L.Pick($"Couldn't open \"{target}\".\n\n{ex.Message}", $"Không thể mở \"{target}\".\n\n{ex.Message}"), "KuryUI", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    /// <summary>Opens KuryUI Terminal (in <paramref name="directory"/> when given, as a new tab if it is already open); if it can't start, falls back to Command Prompt.</summary>
    public static void Terminal(bool newTab = false, string directory = null)
    {
        try { global::KuryUI.Terminal.TerminalWindow.ShowOrActivate(newTab, directory); }
        catch { try { Process.Start(new ProcessStartInfo("cmd.exe") { UseShellExecute = true }); } catch { } }
    }

    public static void RevealInExplorer(string path)
    {
        try
        {
            if (File.Exists(path) || Directory.Exists(path))
                Process.Start("explorer.exe", $"/select,\"{path}\"");
        }
        catch { }
    }

    public static void Settings(string page = "") => Open("ms-settings:" + page);

    public static void Sleep() => Win32.SetSuspendState(false, false, false);

    public static void Lock() => Win32.LockWorkStation();

    public static void Restart()
    {
        if (Confirm(L.Pick("Are you sure you want to restart your computer now?", "Bạn có chắc muốn khởi động lại máy tính ngay bây giờ?"), L.Pick("Restart", "Khởi động lại")))
            Process.Start(new ProcessStartInfo("shutdown", "/r /t 0") { CreateNoWindow = true, UseShellExecute = false });
    }

    public static void ShutDown()
    {
        if (Confirm(L.Pick("Are you sure you want to shut down your computer now?", "Bạn có chắc muốn tắt máy tính ngay bây giờ?"), L.Pick("Shut Down", "Tắt máy")))
            Process.Start(new ProcessStartInfo("shutdown", "/s /t 0") { CreateNoWindow = true, UseShellExecute = false });
    }

    public static void LogOut()
    {
        if (Confirm(L.Pick($"Are you sure you want to sign out {Environment.UserName}?", $"Bạn có chắc muốn đăng xuất tài khoản {Environment.UserName}?"), L.Pick("Log Out", "Đăng xuất")))
            Process.Start(new ProcessStartInfo("shutdown", "/l") { CreateNoWindow = true, UseShellExecute = false });
    }

    private static bool Confirm(string message, string title) =>
        MessageBox.Show(message, title, MessageBoxButton.OKCancel, MessageBoxImage.Question) == MessageBoxResult.OK;
}
