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
    public async Task Updater_DisabledSoUpstreamPearUINeverOverwritesKuryUI()
    {
        Assert.False(Updater.UpdatesEnabled);
        Assert.Null(await Updater.CheckAsync());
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
