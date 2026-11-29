using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using KuryUI.Native;
using Microsoft.Win32;

namespace KuryUI.Core;

/// <summary>
/// Reads apps pinned to the Windows Taskbar (both desktop shortcuts and Microsoft Store / UWP apps)
/// in their left-to-right Taskbar order, resolving Squirrel/PWA/File Explorer targets cleanly for Dock matching.
/// </summary>
internal static class TaskbarPins
{
    private const string TaskbandKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Taskband";
    private const uint SIGDN_NORMALDISPLAY = 0x00000000;
    private const uint SIGDN_DESKTOPABSOLUTEPARSING = 0x80028000;
    private const uint SIGDN_FILESYSPATH = 0x80058000;

    internal sealed record TaskbandEntry(string DisplayName, string ParsingName, string FilePath);
    internal sealed record ShortcutInfo(string TargetPath, string Arguments, string IconLocation);

    public static string UserPinnedTaskbarFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar");

    /// <summary>Reads currently pinned Windows Taskbar apps in Taskbar order, or an empty list when unavailable.</summary>
    public static List<PinnedApp> Load()
    {
        List<PinnedApp> Run()
        {
            byte[] favorites = null;
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(TaskbandKey);
                favorites = key?.GetValue("Favorites") as byte[];
            }
            catch { }

            var taskbandEntries = DecodeTaskbandFavorites(favorites);
            var fallbackLnks = Directory.Exists(UserPinnedTaskbarFolder)
                ? Directory.GetFiles(UserPinnedTaskbarFolder, "*.lnk")
                : Array.Empty<string>();

            return BuildPins(
                taskbandEntries,
                fallbackLnks,
                File.Exists,
                ShellIcons.Exists,
                ResolveShortcut,
                Path.GetFileNameWithoutExtension);
        }

        // Shell COM shortcut resolution requires an STA thread; marshal onto one when called from MTA tests/workers.
        if (Thread.CurrentThread.GetApartmentState() == ApartmentState.STA)
            return Run();

        List<PinnedApp> result = new();
        var t = new Thread(() =>
        {
            try { result = Run(); }
            catch { }
        }) { IsBackground = true, Name = "KuryUI.TaskbarPins" };
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
        return result;
    }

    internal static List<byte[]> ParseTaskbandPidls(byte[] favorites)
    {
        var pidls = new List<byte[]>();
        if (favorites == null || favorites.Length < 5) return pidls;

        int off = 0;
        while (off < favorites.Length)
        {
            byte tag = favorites[off];
            if (tag == 0xFF) break;
            if (off + 5 > favorites.Length) break;

            uint len = BitConverter.ToUInt32(favorites, off + 1);
            if (len == 0 || off + 5L + len > favorites.Length) break;

            var pidl = new byte[len];
            Buffer.BlockCopy(favorites, off + 5, pidl, 0, (int)len);
            pidls.Add(pidl);
            off += 5 + (int)len;
        }
        return pidls;
    }

    internal static List<TaskbandEntry> DecodeTaskbandFavorites(byte[] favorites)
    {
        var entries = new List<TaskbandEntry>();
        foreach (var pidl in ParseTaskbandPidls(favorites))
        {
            string parsing = GetPidlName(pidl, SIGDN_DESKTOPABSOLUTEPARSING);
            string filePath = GetPidlName(pidl, SIGDN_FILESYSPATH);
            string display = GetPidlName(pidl, SIGDN_NORMALDISPLAY);
            if (string.IsNullOrWhiteSpace(parsing) && string.IsNullOrWhiteSpace(filePath)) continue;
            entries.Add(new TaskbandEntry(display, parsing, filePath));
        }
        return entries;
    }

    internal static List<PinnedApp> BuildPins(
        IReadOnlyList<TaskbandEntry> taskbandEntries,
        IReadOnlyList<string> fallbackLnkPaths,
        Func<string, bool> fileExists,
        Func<string, bool> shellExists,
        Func<string, ShortcutInfo> shortcutResolver,
        Func<string, string> displayNameForLnk)
    {
        var list = new List<PinnedApp>();
        var seenTargets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void TryAddLnk(string lnkPath, string displayName)
        {
            if (string.IsNullOrWhiteSpace(lnkPath) || !fileExists(lnkPath)) return;
            if (!seenTargets.Add(lnkPath)) return;

            var info = shortcutResolver(lnkPath);
            string name = CleanLnkDisplayName(displayName) ?? CleanLnkDisplayName(displayNameForLnk(lnkPath)) ?? Path.GetFileNameWithoutExtension(lnkPath);
            string exe = ResolveEffectiveExePath(lnkPath, info?.TargetPath, info?.Arguments, info?.IconLocation);
            list.Add(new PinnedApp { Name = name, Target = lnkPath, ExePath = exe });
        }

        if (taskbandEntries != null)
        {
            foreach (var e in taskbandEntries)
            {
                string path = !string.IsNullOrWhiteSpace(e.FilePath)
                    ? e.FilePath
                    : (!string.IsNullOrWhiteSpace(e.ParsingName) && e.ParsingName.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) ? e.ParsingName : null);

                if (path != null)
                {
                    TryAddLnk(path, e.DisplayName);
                    continue;
                }

                if (string.IsNullOrWhiteSpace(e.ParsingName)) continue;
                string target = e.ParsingName.StartsWith("shell:", StringComparison.OrdinalIgnoreCase)
                    ? e.ParsingName
                    : @"shell:AppsFolder\" + e.ParsingName;

                if (!seenTargets.Contains(target) && shellExists(target))
                {
                    seenTargets.Add(target);
                    string name = !string.IsNullOrWhiteSpace(e.DisplayName)
                        ? e.DisplayName
                        : FallbackNameFromAumid(e.ParsingName);
                    list.Add(new PinnedApp { Name = name, Target = target });
                }
            }
        }

        // Fall back to User Pinned\TaskBar shortcuts if Taskband registry data was empty or unreadable.
        if (list.Count == 0 && fallbackLnkPaths != null)
        {
            foreach (string lnk in fallbackLnkPaths.OrderBy(p => p, StringComparer.CurrentCultureIgnoreCase))
                TryAddLnk(lnk, null);
        }

        return list;
    }

    internal static string ResolveEffectiveExePath(string lnkPath, string targetPath, string arguments, string iconLocation)
    {
        if (!string.IsNullOrWhiteSpace(targetPath))
        {
            string expanded = Environment.ExpandEnvironmentVariables(targetPath.Trim());
            if (Path.GetFileName(expanded).Equals("Update.exe", StringComparison.OrdinalIgnoreCase)
                && TryExtractProcessStartExe(arguments, out string squirrelExe))
            {
                string resolved = FindLatestSquirrelExe(Path.GetDirectoryName(expanded), squirrelExe);
                if (resolved != null) return resolved;
            }
            if (expanded.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                return expanded;
        }

        string fileName = string.IsNullOrWhiteSpace(lnkPath) ? "" : Path.GetFileName(lnkPath);
        if (fileName.Equals("File Explorer.lnk", StringComparison.OrdinalIgnoreCase)
            || (!string.IsNullOrWhiteSpace(iconLocation) && iconLocation.Contains("explorer.exe", StringComparison.OrdinalIgnoreCase)))
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
        }
        return null;
    }

    internal static bool TryExtractProcessStartExe(string arguments, out string exeName)
    {
        exeName = null;
        if (string.IsNullOrWhiteSpace(arguments)) return false;
        var m = Regex.Match(arguments, @"--processStart(?:=|\s+)(?:""([^""]+)""|(\S+))", RegexOptions.IgnoreCase);
        if (!m.Success) return false;
        string candidate = Path.GetFileName(m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value);
        if (string.IsNullOrWhiteSpace(candidate) || !candidate.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return false;
        exeName = candidate;
        return true;
    }

    private static string FindLatestSquirrelExe(string rootDir, string exeName)
    {
        try
        {
            if (string.IsNullOrEmpty(rootDir) || !Directory.Exists(rootDir)) return null;
            foreach (string dir in Directory.GetDirectories(rootDir, "app-*").OrderByDescending(d => d, StringComparer.OrdinalIgnoreCase))
            {
                string candidate = Path.Combine(dir, exeName);
                if (File.Exists(candidate)) return candidate;
            }
        }
        catch { }
        return null;
    }

    private static string CleanLnkDisplayName(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        string trimmed = raw.Trim();
        return trimmed.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) ? trimmed[..^4] : trimmed;
    }

    private static string FallbackNameFromAumid(string parsingName)
    {
        int bang = parsingName.IndexOf('!');
        if (bang >= 0 && bang + 1 < parsingName.Length) return parsingName[(bang + 1)..];
        int underscore = parsingName.IndexOf('_');
        return underscore > 0 ? parsingName[..underscore] : parsingName;
    }

    private static string GetPidlName(byte[] pidl, uint sigdn)
    {
        if (pidl == null || pidl.Length == 0) return null;
        IntPtr ptr = Marshal.AllocHGlobal(pidl.Length);
        try
        {
            Marshal.Copy(pidl, 0, ptr, pidl.Length);
            if (SHGetNameFromIDList(ptr, sigdn, out IntPtr namePtr) == 0 && namePtr != IntPtr.Zero)
            {
                try { return Marshal.PtrToStringUni(namePtr); }
                finally { Marshal.FreeCoTaskMem(namePtr); }
            }
        }
        catch { }
        finally { Marshal.FreeHGlobal(ptr); }
        return null;
    }

    private static ShortcutInfo ResolveShortcut(string lnkPath)
    {
        try
        {
            var link = (IShellLinkW)new ShellLink();
            try
            {
                ((IPersistFile)link).Load(lnkPath, 0 /*STGM_READ*/);
                var target = new StringBuilder(1024);
                if (link.GetPath(target, target.Capacity, IntPtr.Zero, 4 /*SLGP_RAWPATH*/) != 0 || target.Length == 0)
                {
                    target.Clear();
                    link.GetPath(target, target.Capacity, IntPtr.Zero, 0);
                }
                var args = new StringBuilder(2048);
                link.GetArguments(args, args.Capacity);
                var icon = new StringBuilder(1024);
                link.GetIconLocation(icon, icon.Capacity, out _);
                return new ShortcutInfo(target.ToString(), args.ToString(), icon.ToString());
            }
            finally { Marshal.FinalReleaseComObject(link); }
        }
        catch { return new ShortcutInfo(null, null, null); }
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHGetNameFromIDList(IntPtr pidl, uint sigdnName, out IntPtr ppszName);

    [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
    private class ShellLink { }

    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
    private interface IShellLinkW
    {
        int GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszFile, int cch, IntPtr pfd, uint fFlags);
        int GetIDList(out IntPtr ppidl);
        int SetIDList(IntPtr pidl);
        int GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszName, int cch);
        int SetDescription([MarshalAs(UnmanagedType.LPWStr)] string pszName);
        int GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszDir, int cch);
        int SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string pszDir);
        int GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszArgs, int cch);
        int SetArguments([MarshalAs(UnmanagedType.LPWStr)] string pszArgs);
        int GetHotkey(out short pwHotkey);
        int SetHotkey(short wHotkey);
        int GetShowCmd(out int piShowCmd);
        int SetShowCmd(int iShowCmd);
        int GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszIconPath, int cch, out int piIcon);
        int SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string pszIconPath, int iIcon);
        int SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string pszPathRel, uint dwReserved);
        int Resolve(IntPtr hwnd, uint fFlags);
        int SetPath([MarshalAs(UnmanagedType.LPWStr)] string pszFile);
    }

    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("0000010b-0000-0000-C000-000000000046")]
    private interface IPersistFile
    {
        int GetClassID(out Guid pClassID);
        int IsDirty();
        int Load([MarshalAs(UnmanagedType.LPWStr)] string pszFileName, uint dwMode);
        int Save([MarshalAs(UnmanagedType.LPWStr)] string pszFileName, [MarshalAs(UnmanagedType.Bool)] bool fRemember);
        int SaveCompleted([MarshalAs(UnmanagedType.LPWStr)] string pszFileName);
        int GetCurFile([MarshalAs(UnmanagedType.LPWStr)] out string ppszFileName);
    }
}
