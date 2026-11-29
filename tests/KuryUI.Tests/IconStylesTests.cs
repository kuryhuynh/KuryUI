using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KuryUI.Core;
using KuryUI.Native;
using Xunit;

namespace KuryUI.Tests;

public sealed class IconStylesTests
{
    private static void RunOnSta(Action action)
    {
        Exception failure = null;
        var thread = new Thread(() =>
        {
            try { action(); }
            catch (Exception ex) { failure = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure != null) throw new AggregateException(failure);
    }

    private static void WithCleanIconSettings(Action body)
    {
        var s = SettingsStore.Current;
        string prevStyle = s.IconStyle;
        var prevStyleOverrides = s.IconStyleOverrides;
        var prevMacOverrides = s.MacIconOverrides;
        bool prevMacEnabled = s.MacIconsEnabled;
        string prevApiKey = s.MacIconsApiKey;
        string prevMonth = s.MacIconsMonth;
        int prevSearches = s.MacIconsSearches;
        bool prevDark = L.IsVi;
        try
        {
            body();
        }
        finally
        {
            s.IconStyle = prevStyle;
            s.IconStyleOverrides = prevStyleOverrides;
            s.MacIconOverrides = prevMacOverrides;
            s.MacIconsEnabled = prevMacEnabled;
            s.MacIconsApiKey = prevApiKey;
            s.MacIconsMonth = prevMonth;
            s.MacIconsSearches = prevSearches;
            ShellIcons.InvalidateAll();
        }
    }

    [Fact]
    public void Key_NormalizesPathsSystemAppsAndNullInputs()
    {
        Assert.Null(IconStyles.Key(null));
        Assert.Equal("", IconStyles.Key(""));
        Assert.Equal(@"::{645ff040-5081-101b-9f08-00aa002f954e}", IconStyles.Key(IconStyles.BinSource));
        Assert.Equal(
            @"c:\windows\explorer.exe",
            IconStyles.Key(@"shell:AppsFolder\Microsoft.Windows.Explorer"));
        Assert.Equal(
            @"c:\windows\explorer.exe",
            IconStyles.Key(@"C:\Windows\System32\..\explorer.exe"));
    }

    [Fact]
    public void StyleFor_ResolvesGlobalAliasOverrideAndFallbackOrder()
    {
        WithCleanIconSettings(() =>
        {
            var s = SettingsStore.Current;
            s.IconStyle = null;
            s.IconStyleOverrides = null;
            Assert.Equal(IconStyles.Original, IconStyles.Global);
            Assert.Equal(IconStyles.Original, IconStyles.StyleFor(@"C:\Apps\demo.exe"));

            s.IconStyle = "UnknownStyle";
            Assert.Equal(IconStyles.Original, IconStyles.Global);

            s.IconStyle = IconStyles.Mixed;
            Assert.Equal(IconStyles.WhiteSur, IconStyles.Global);
            Assert.Equal(IconStyles.WhiteSur, IconStyles.StyleFor(@"C:\Apps\demo.exe"));

            s.IconStyle = IconStyles.Original;
            s.IconStyleOverrides = new Dictionary<string, string>
            {
                [@"c:\apps\demo.exe"] = IconStyles.BigSur,
                ["RawLegacyKey"] = IconStyles.WhiteSur,
            };

            Assert.Equal(IconStyles.BigSur, IconStyles.StyleFor(@"C:\Apps\sub\..\demo.exe"));
            Assert.Equal(IconStyles.WhiteSur, IconStyles.StyleFor("RawLegacyKey"));
            Assert.Equal(IconStyles.Original, IconStyles.StyleFor(null));
        });
    }

    [Fact]
    public void MacIcons_UsedThisMonth_ResetsAcrossKeysAndMonths()
    {
        WithCleanIconSettings(() =>
        {
            var s = SettingsStore.Current;
            string currentYm = DateTime.Now.ToString("yyyy-MM");

            // Compute expected hash key via a second read/check cycle: test two distinct keys isolate counts.
            s.MacIconsApiKey = "key-alpha-123";
            s.MacIconsMonth = "";
            s.MacIconsSearches = 9;
            Assert.Equal(0, MacIcons.UsedThisMonth());

            // Compute KeyId behavior indirectly by building a matching entry for current month via SHA1 prefix.
            static string KeyId(string k) => Convert.ToHexString(
                System.Security.Cryptography.SHA1.HashData(System.Text.Encoding.UTF8.GetBytes((k ?? "").Trim())))[..8];

            s.MacIconsMonth = $"{currentYm}|{KeyId("key-alpha-123")}";
            s.MacIconsSearches = 17;
            Assert.Equal(17, MacIcons.UsedThisMonth());

            // Switching API key resets visible usage count to 0 even in the same month.
            s.MacIconsApiKey = "key-beta-456";
            Assert.Equal(0, MacIcons.UsedThisMonth());

            // Stale month resets count even with matching key.
            s.MacIconsMonth = $"1999-01|{KeyId("key-beta-456")}";
            Assert.Equal(0, MacIcons.UsedThisMonth());
        });
    }

    [Fact]
    public void MacIcons_OverrideFor_ChecksEnabledAndExistingFile()
    {
        WithCleanIconSettings(() =>
        {
            var s = SettingsStore.Current;
            string tempIcon = Path.Combine(Path.GetTempPath(), $"kuryui-icon-{Guid.NewGuid():N}.png");
            File.WriteAllBytes(tempIcon, new byte[] { 1, 2, 3, 4 });
            try
            {
                s.MacIconsEnabled = true;
                s.MacIconOverrides = new Dictionary<string, string>
                {
                    [@"c:\apps\demo.exe"] = tempIcon,
                    [@"c:\apps\missing.exe"] = tempIcon + ".missing",
                };

                Assert.Equal(tempIcon, MacIcons.OverrideFor(@"C:\Apps\demo.exe"));
                Assert.Null(MacIcons.OverrideFor(@"C:\Apps\missing.exe"));
                Assert.Null(MacIcons.OverrideFor(""));

                s.MacIconsEnabled = false;
                Assert.Null(MacIcons.OverrideFor(@"C:\Apps\demo.exe"));
            }
            finally
            {
                try { File.Delete(tempIcon); } catch { }
            }
        });
    }

    [Fact]
    public void ShellIcons_InvalidateAndInvalidateAll_ClearsMatchingAndEquivalentKeys()
    {
        ShellIcons.InvalidateAll();
        try
        {
            var px = new byte[4 * 4 * 4];
            var bmp = BitmapSource.Create(4, 4, 96, 96, PixelFormats.Pbgra32, null, px, 16);
            bmp.Freeze();

            ShellIcons.CachePut(@"C:\Apps\demo.exe|128", bmp);
            ShellIcons.CachePut(@"C:\Apps\other.exe|128", bmp);
            ShellIcons.CachePut(IconStyles.BinSource + "|128", bmp);

            // Relative equivalent path invalidates canonical cached entry via IconStyles.Key matching.
            ShellIcons.Invalidate(@"C:\Apps\sub\..\demo.exe");
            Assert.Null(ShellIcons.TryGetCached(@"C:\Apps\demo.exe", 128));
            Assert.NotNull(ShellIcons.TryGetCached(@"C:\Apps\other.exe", 128));
            Assert.NotNull(ShellIcons.TryGetCached(IconStyles.BinSource, 128));

            ShellIcons.InvalidateAll();
            Assert.Null(ShellIcons.TryGetCached(@"C:\Apps\other.exe", 128));
            Assert.Null(ShellIcons.TryGetCached(IconStyles.BinSource, 128));
        }
        finally
        {
            ShellIcons.InvalidateAll();
        }
    }

    [Fact]
    public void ShellIcons_NormalizeAndTile_HandleOpaqueAndFullyTransparentBitmaps()
    {
        RunOnSta(() =>
        {
            Assert.Null(ShellIcons.Normalize(null));
            Assert.Null(ShellIcons.Tile(null));

            // 1. Fully transparent image has no artwork bounds -> Normalize returns input cleanly without crashing.
            var transparentPx = new byte[16 * 16 * 4];
            var transparent = BitmapSource.Create(16, 16, 96, 96, PixelFormats.Pbgra32, null, transparentPx, 16 * 4);
            transparent.Freeze();
            Assert.Same(transparent, ShellIcons.Normalize(transparent));

            // 2. Centered opaque artwork produces frozen square Pbgra32 output >= 256x256 for Normalize and preserves size for Tile.
            var artPx = new byte[64 * 64 * 4];
            for (int y = 20; y < 44; y++)
            {
                for (int x = 20; x < 44; x++)
                {
                    int off = (y * 64 + x) * 4;
                    artPx[off] = 200;
                    artPx[off + 1] = 100;
                    artPx[off + 2] = 50;
                    artPx[off + 3] = 255;
                }
            }
            var art = BitmapSource.Create(64, 64, 96, 96, PixelFormats.Pbgra32, null, artPx, 64 * 4);
            art.Freeze();

            var normalized = Assert.IsAssignableFrom<BitmapSource>(ShellIcons.Normalize(art));
            Assert.True(normalized.IsFrozen);
            Assert.Equal(256, normalized.PixelWidth);
            Assert.Equal(256, normalized.PixelHeight);

            var tiled = Assert.IsAssignableFrom<BitmapSource>(ShellIcons.Tile(art));
            Assert.True(tiled.IsFrozen);
            Assert.Equal(64, tiled.PixelWidth);
            Assert.Equal(64, tiled.PixelHeight);
        });
    }

    [Fact]
    public void Localization_IconStyleLabel_HandlesKnownAndFallbackValues()
    {
        string original = L.IconStyleLabel(IconStyles.Original);
        string bigSur = L.IconStyleLabel(IconStyles.BigSur);
        string whiteSur = L.IconStyleLabel(IconStyles.WhiteSur);

        Assert.False(string.IsNullOrWhiteSpace(original));
        Assert.False(string.IsNullOrWhiteSpace(bigSur));
        Assert.False(string.IsNullOrWhiteSpace(whiteSur));
        Assert.Equal(whiteSur, L.IconStyleLabel(IconStyles.Mixed));
        Assert.Equal(original, L.IconStyleLabel("CustomStyle"));
        Assert.Equal(original, L.IconStyleLabel(null));
    }
}
