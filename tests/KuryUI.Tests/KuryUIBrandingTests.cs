using System.IO;
using KuryUI.Core;
using Xunit;

namespace KuryUI.Tests;

public sealed class KuryUIBrandingTests
{
    [Fact]
    public void Identity_UsesKuryUIAssemblyAndIsolatedAppDataFolder()
    {
        Assert.Equal("KuryUI", typeof(SettingsStore).Assembly.GetName().Name);
        Assert.EndsWith(Path.DirectorySeparatorChar + "KuryUI", SettingsStore.Folder, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("PearUI", SettingsStore.Folder, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("kuryhuynh", ProjectInfo.Owner);
        Assert.Equal("KuryUI", ProjectInfo.Repo);
        Assert.Equal("guruswarupa", ProjectInfo.UpstreamOwner);
        Assert.Equal("PearUI", ProjectInfo.UpstreamRepo);
        Assert.Equal("0898140910", ProjectInfo.BankAccountNumber);
        Assert.Equal("msgswarupa@oksbi", ProjectInfo.UpiId);
    }

    [Fact]
    public void EmbeddedResources_ResolveUnderKuryUINamespace()
    {
        Assert.NotEmpty(Debloat.All);
        Assert.NotEmpty(ProjectInfo.BuiltInApps());
        using var bankQr = typeof(SettingsStore).Assembly.GetManifestResourceStream("KuryUI.bank-qr.jpg");
        Assert.NotNull(bankQr);
        Assert.True(bankQr!.Length > 1000);
    }

    [Fact]
    public void Support_ExcludesBuyMeACoffeeShowsBothSponsorsAndKeepsContributors()
    {
        var funding = ProjectInfo.ParseFunding("github: [kuryhuynh, guruswarupa]\nbuy_me_a_coffee: guruswarupa\n");
        Assert.Equal(2, funding.Count);
        Assert.Equal("GitHub Sponsors (kuryhuynh)", funding[0].Title);
        Assert.Equal("https://github.com/sponsors/kuryhuynh", funding[0].Url);
        Assert.Equal("GitHub Sponsors (guruswarupa)", funding[1].Title);
        Assert.Equal("https://github.com/sponsors/guruswarupa", funding[1].Url);
        Assert.DoesNotContain(funding, l => l.Title.Contains("Buy Me a Coffee", StringComparison.OrdinalIgnoreCase));

        var contributors = ProjectInfo.MergeContributors(
            Array.Empty<Contributor>(),
            new[]
            {
                new Contributor("guruswarupa", "https://github.com/guruswarupa", "https://avatars.githubusercontent.com/u/112751363?v=4", 41),
            });
        Assert.Equal(2, contributors.Count);
        Assert.Contains(contributors, c => c.Login == "guruswarupa" && c.Contributions == 41);
        Assert.Contains(contributors, c => c.Login == "kuryhuynh");

        var offlineFallback = ProjectInfo.MergeContributors(null, null);
        Assert.Contains(offlineFallback, c => c.Login == "guruswarupa");
        Assert.Contains(offlineFallback, c => c.Login == "kuryhuynh");
    }

    [Fact]
    public void Updater_TargetsKuryUIRepoAndParsesReleasesCleanly()
    {
        Assert.True(Updater.UpdatesEnabled);
        Assert.Equal("kuryhuynh/KuryUI", Updater.Repo);

        Assert.Null(Updater.ParseReleaseJson(null, new Version(1, 6, 0)));
        Assert.Null(Updater.ParseReleaseJson("{bad", new Version(1, 6, 0)));

        const string sampleJson = """
            {
              "tag_name": "v1.6.1",
              "html_url": "https://github.com/kuryhuynh/KuryUI/releases/tag/v1.6.1",
              "body": "Bug fixes",
              "assets": [
                {
                  "name": "other.zip",
                  "browser_download_url": "https://github.com/kuryhuynh/KuryUI/releases/download/v1.6.1/other.zip",
                  "size": 100
                },
                {
                  "name": "KuryUI-Setup-1.6.1.exe",
                  "browser_download_url": "https://github.com/kuryhuynh/KuryUI/releases/download/v1.6.1/KuryUI-Setup-1.6.1.exe",
                  "size": 64000000,
                  "digest": "sha256:abcdef123456"
                }
              ]
            }
            """;

        // Same or newer local version -> no update needed
        Assert.Null(Updater.ParseReleaseJson(sampleJson, new Version(1, 6, 1)));
        Assert.Null(Updater.ParseReleaseJson(sampleJson, new Version(1, 7, 0)));

        // Older local version -> returns installer info cleanly
        var release = Updater.ParseReleaseJson(sampleJson, new Version(1, 6, 0));
        Assert.NotNull(release);
        Assert.Equal(new Version(1, 6, 1), release!.Version);
        Assert.Equal("v1.6.1", release.Tag);
        Assert.Equal("KuryUI-Setup-1.6.1.exe", release.AssetName);
        Assert.Equal("abcdef123456", release.Sha256);
        Assert.Equal(64000000, release.AssetSize);
    }

    [Fact]
    public void FindLegacySettingsFile_PrefersPearUIThenMacUIAndHandlesMissing()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"kuryui-mig-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempRoot);
        try
        {
            Assert.Null(SettingsStore.FindLegacySettingsFile(null));
            Assert.Null(SettingsStore.FindLegacySettingsFile(""));
            Assert.Null(SettingsStore.FindLegacySettingsFile(tempRoot));

            string macDir = Path.Combine(tempRoot, "MacUI");
            Directory.CreateDirectory(macDir);
            string macFile = Path.Combine(macDir, "settings.json");
            File.WriteAllText(macFile, "{}");
            Assert.Equal(macFile, SettingsStore.FindLegacySettingsFile(tempRoot));

            string pearDir = Path.Combine(tempRoot, "PearUI");
            Directory.CreateDirectory(pearDir);
            string pearFile = Path.Combine(pearDir, "settings.json");
            File.WriteAllText(pearFile, "{}");
            Assert.Equal(pearFile, SettingsStore.FindLegacySettingsFile(tempRoot));
        }
        finally
        {
            try { Directory.Delete(tempRoot, true); } catch { }
        }
    }

    [Fact]
    public void Localization_TitleAndAboutStringsUseKuryUINotPearUI()
    {
        Assert.Equal("KuryUI Settings", L.Get("SettingsTitle"));
        Assert.Contains("KuryUI", L.Get("AboutSection"));
        Assert.DoesNotContain("PearUI", L.Get("AboutSection"));
        Assert.DoesNotContain("PearUI", L.Get("QuitKuryUI"));
    }
}
