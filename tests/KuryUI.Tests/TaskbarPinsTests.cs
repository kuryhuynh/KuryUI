using System.IO;
using KuryUI.Core;
using Xunit;

namespace KuryUI.Tests;

public sealed class TaskbarPinsTests
{
    private static byte[] MakeFavoritesBlob(params byte[][] records)
    {
        using var ms = new MemoryStream();
        foreach (var r in records)
        {
            ms.WriteByte(0x00);
            ms.Write(BitConverter.GetBytes((uint)r.Length));
            ms.Write(r);
        }
        ms.WriteByte(0xFF);
        return ms.ToArray();
    }

    [Fact]
    public void ParseTaskbandPidls_HandlesMalformedEmptyAndValidStreams()
    {
        Assert.Empty(TaskbarPins.ParseTaskbandPidls(null));
        Assert.Empty(TaskbarPins.ParseTaskbandPidls(Array.Empty<byte>()));
        Assert.Empty(TaskbarPins.ParseTaskbandPidls(new byte[] { 0x00, 0x04, 0x00 })); // truncated header
        Assert.Empty(TaskbarPins.ParseTaskbandPidls(new byte[] { 0xFF }));

        // Zero-length record stops cleanly
        Assert.Empty(TaskbarPins.ParseTaskbandPidls(new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00 }));

        // Overlong length beyond buffer bounds stops cleanly without partial garbage
        Assert.Empty(TaskbarPins.ParseTaskbandPidls(new byte[] { 0x00, 0x99, 0x00, 0x00, 0x00, 0x01, 0x02 }));

        var blob = MakeFavoritesBlob(new byte[] { 1, 2, 3 }, new byte[] { 10, 20, 30, 40 });
        var parsed = TaskbarPins.ParseTaskbandPidls(blob);
        Assert.Equal(2, parsed.Count);
        Assert.Equal(new byte[] { 1, 2, 3 }, parsed[0]);
        Assert.Equal(new byte[] { 10, 20, 30, 40 }, parsed[1]);
    }

    [Fact]
    public void TryExtractProcessStartExe_ParsesSquirrelArguments()
    {
        Assert.False(TaskbarPins.TryExtractProcessStartExe(null, out _));
        Assert.False(TaskbarPins.TryExtractProcessStartExe("", out _));
        Assert.False(TaskbarPins.TryExtractProcessStartExe("--source-shortcut-location=taskbar", out _));
        Assert.False(TaskbarPins.TryExtractProcessStartExe("--processStart readme.txt", out _));

        Assert.True(TaskbarPins.TryExtractProcessStartExe("--processStart Discord.exe", out string exe1));
        Assert.Equal("Discord.exe", exe1);

        Assert.True(TaskbarPins.TryExtractProcessStartExe("--processStart=\"My App.exe\" --other", out string exe2));
        Assert.Equal("My App.exe", exe2);
    }

    [Fact]
    public void ResolveEffectiveExePath_ResolvesNewestSquirrelAppAndExplorerVirtualLnk()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"kuryui-sq-{Guid.NewGuid():N}");
        try
        {
            string oldDir = Path.Combine(tempRoot, "app-1.0.9001");
            string newDir = Path.Combine(tempRoot, "app-1.0.9102");
            Directory.CreateDirectory(oldDir);
            Directory.CreateDirectory(newDir);
            string oldExe = Path.Combine(oldDir, "Discord.exe");
            string newExe = Path.Combine(newDir, "Discord.exe");
            File.WriteAllBytes(oldExe, Array.Empty<byte>());
            File.WriteAllBytes(newExe, Array.Empty<byte>());

            string updateExe = Path.Combine(tempRoot, "Update.exe");
            Assert.Equal(
                newExe,
                TaskbarPins.ResolveEffectiveExePath(
                    @"C:\TaskBar\Discord.lnk",
                    updateExe,
                    "--processStart Discord.exe",
                    null));

            // When no app-* directory exists, falls back to Update.exe cleanly.
            Directory.Delete(oldDir, true);
            Directory.Delete(newDir, true);
            Assert.Equal(
                updateExe,
                TaskbarPins.ResolveEffectiveExePath(
                    @"C:\TaskBar\Discord.lnk",
                    updateExe,
                    "--processStart Discord.exe",
                    null));

            // Virtual File Explorer shortcut resolves explorer.exe even without TargetPath.
            string expectedExplorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
            Assert.Equal(
                expectedExplorer,
                TaskbarPins.ResolveEffectiveExePath(@"C:\TaskBar\File Explorer.lnk", "", "", @"%windir%\explorer.exe,0"));
        }
        finally
        {
            try { Directory.Delete(tempRoot, true); } catch { }
        }
    }

    [Fact]
    public void BuildPins_PreservesTaskbandOrderFiltersMissingAndFallsBackWhenEmpty()
    {
        var entries = new List<TaskbarPins.TaskbandEntry>
        {
            new("File Explorer.lnk", @"C:\TB\File Explorer.lnk", @"C:\TB\File Explorer.lnk"),
            new("Missing App", @"C:\TB\Gone.lnk", @"C:\TB\Gone.lnk"),
            new("Brave", @"C:\TB\Brave.lnk", @"C:\TB\Brave.lnk"),
            new("Claude", @"Claude_pzs8sxrjxfjjc!Claude", null),
            new("MissingStore", @"Dead_123!App", null),
            new("Brave", @"C:\TB\Brave.lnk", @"C:\TB\Brave.lnk"), // duplicate skipped
        };

        var shortcuts = new Dictionary<string, TaskbarPins.ShortcutInfo>(StringComparer.OrdinalIgnoreCase)
        {
            [@"C:\TB\File Explorer.lnk"] = new("", "", @"%windir%\explorer.exe,0"),
            [@"C:\TB\Brave.lnk"] = new(@"C:\Apps\brave.exe", "--flag", @"C:\Apps\brave.exe,0"),
            [@"C:\TB\Fallback.lnk"] = new(@"C:\Apps\fallback.exe", "", ""),
        };

        var pins = TaskbarPins.BuildPins(
            entries,
            new[] { @"C:\TB\Fallback.lnk" },
            p => shortcuts.ContainsKey(p) && !p.EndsWith("Gone.lnk", StringComparison.OrdinalIgnoreCase),
            t => t.Equals(@"shell:AppsFolder\Claude_pzs8sxrjxfjjc!Claude", StringComparison.OrdinalIgnoreCase),
            p => shortcuts[p],
            Path.GetFileNameWithoutExtension);

        Assert.Equal(3, pins.Count);
        Assert.Equal("File Explorer", pins[0].Name);
        Assert.Equal(@"C:\TB\File Explorer.lnk", pins[0].Target);
        Assert.EndsWith(@"\explorer.exe", pins[0].ExePath, StringComparison.OrdinalIgnoreCase);

        Assert.Equal("Brave", pins[1].Name);
        Assert.Equal(@"C:\Apps\brave.exe", pins[1].ExePath);

        Assert.Equal("Claude", pins[2].Name);
        Assert.Equal(@"shell:AppsFolder\Claude_pzs8sxrjxfjjc!Claude", pins[2].Target);

        // Fallback to TaskBar folder .lnk list when Taskband has no valid items
        var fallbackOnly = TaskbarPins.BuildPins(
            Array.Empty<TaskbarPins.TaskbandEntry>(),
            new[] { @"C:\TB\Fallback.lnk" },
            p => shortcuts.ContainsKey(p),
            _ => false,
            p => shortcuts[p],
            Path.GetFileNameWithoutExtension);

        var only = Assert.Single(fallbackOnly);
        Assert.Equal("Fallback", only.Name);
        Assert.Equal(@"C:\Apps\fallback.exe", only.ExePath);
    }

    [Fact]
    public void Load_ReadsCurrentUserTaskbarSafelyOnAnyApartment()
    {
        var loaded = TaskbarPins.Load();
        Assert.NotNull(loaded);
        foreach (var p in loaded)
        {
            Assert.False(string.IsNullOrWhiteSpace(p.Name));
            Assert.False(string.IsNullOrWhiteSpace(p.Target));
        }
    }
}
