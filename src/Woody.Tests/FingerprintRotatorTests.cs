using System.Threading.Tasks;
using Woody.Configuration;
using Woody.Fingerprint;
using Xunit;

namespace Woody.Tests;

public class FingerprintRotatorTests
{
    private static FingerprintRotator CreateRotator(string browserType, bool enableRotation = true)
        => new(new BrowserStealthOptions { Enabled = true, Browser = browserType }, enableRotation);

    [Fact]
    public void GetDefaultFingerprint_ForMsEdge_ReturnsEdgeUserAgent()
    {
        var fp = CreateRotator("msedge").GetDefaultFingerprint("msedge");
        Assert.Contains("Edg/", fp.UserAgent);
        Assert.Contains("Chrome", fp.UserAgent);
        Assert.Contains("Windows NT", fp.UserAgent);
    }

    [Fact]
    public void GetDefaultFingerprint_ForChromium_ReturnsChromeUserAgent()
    {
        var fp = CreateRotator("chromium").GetDefaultFingerprint("chromium");
        Assert.DoesNotContain("Edg/", fp.UserAgent);
        Assert.Contains("Chrome", fp.UserAgent);
    }

    [Fact]
    public void GetDefaultFingerprint_Chrome_AliasMapsToChromium()
    {
        var fp = CreateRotator("chrome").GetDefaultFingerprint("chrome");
        Assert.DoesNotContain("Edg/", fp.UserAgent);
        Assert.Contains("Chrome", fp.UserAgent);
    }

    [Fact]
    public void GetDefaultFingerprint_Edge_ReturnsEdgeSecChUa()
    {
        var fp = CreateRotator("msedge").GetDefaultFingerprint("msedge");
        Assert.Contains("Microsoft Edge", fp.SecChUa);
        Assert.Contains("Chromium", fp.SecChUa);
    }

    [Fact]
    public void GetDefaultFingerprint_Chromium_ReturnsChromeSecChUa()
    {
        var fp = CreateRotator("chromium").GetDefaultFingerprint("chromium");
        Assert.DoesNotContain("Microsoft Edge", fp.SecChUa);
        Assert.Contains("Google Chrome", fp.SecChUa);
    }

    [Fact]
    public async Task GetNextFingerprintAsync_IsConsistentPerHost()
    {
        var rotator = CreateRotator("msedge");
        var first = await rotator.GetNextFingerprintAsync("example.com");
        for (var i = 0; i < 10; i++)
        {
            var fp = await rotator.GetNextFingerprintAsync("example.com");
            Assert.Equal(first.UserAgent, fp.UserAgent);
            Assert.Contains("Edg/", fp.UserAgent);
        }
    }

    [Fact]
    public async Task GetNextFingerprintAsync_Chromium_StaysChrome()
    {
        var rotator = CreateRotator("chromium");
        for (var i = 0; i < 10; i++)
        {
            var fp = await rotator.GetNextFingerprintAsync($"host-{i}.example.com");
            Assert.DoesNotContain("Edg/", fp.UserAgent);
            Assert.Contains("Chrome", fp.UserAgent);
        }
    }

    [Fact]
    public async Task GetNextFingerprintAsync_WithoutRotation_UsesFirstUserAgent()
    {
        var rotator = CreateRotator("msedge", enableRotation: false);
        var fp1 = await rotator.GetNextFingerprintAsync("a.example.com");
        var fp2 = await rotator.GetNextFingerprintAsync("b.example.com");
        Assert.Equal(fp1.UserAgent, fp2.UserAgent);
    }

    [Fact]
    public async Task GetNextFingerprintAsync_ForMsEdge_ReturnsEdgeUserAgents()
    {
        var rotator = CreateRotator("msedge");
        for (var i = 0; i < 10; i++)
        {
            var fp = await rotator.GetNextFingerprintAsync($"edge-host-{i}.example.com");
            Assert.Contains("Edg/", fp.UserAgent);
            Assert.Contains("Chrome", fp.UserAgent);
            Assert.Contains("Windows NT", fp.UserAgent);
        }
    }

    [Fact]
    public void GetDefaultFingerprint_ForFirefox_ReturnsGeckoUserAgent()
    {
        var fp = CreateRotator("firefox").GetDefaultFingerprint("firefox");
        Assert.Contains("Firefox", fp.UserAgent);
        Assert.Contains("Gecko", fp.UserAgent);
        Assert.DoesNotContain("Chrome", fp.UserAgent);
        Assert.DoesNotContain("Edg", fp.UserAgent);
    }

    [Fact]
    public void GetDefaultFingerprint_ForSafari_ReturnsAppleWebKitUserAgent()
    {
        var fp = CreateRotator("safari").GetDefaultFingerprint("safari");
        Assert.Contains("Safari", fp.UserAgent);
        Assert.Contains("AppleWebKit", fp.UserAgent);
        Assert.DoesNotContain("Chrome", fp.UserAgent);
        Assert.DoesNotContain("Edg", fp.UserAgent);
    }

    [Fact]
    public async Task GetNextFingerprintAsync_SecChUaVersionMatchesUserAgent()
    {
        var rotator = CreateRotator("chromium");
        for (var i = 0; i < 30; i++)
        {
            var fp = await rotator.GetNextFingerprintAsync($"version-host-{i}.example.com");
            var marker = "Chrome/";
            var start = fp.UserAgent.IndexOf(marker, StringComparison.Ordinal) + marker.Length;
            var end = start;
            while (end < fp.UserAgent.Length && char.IsDigit(fp.UserAgent[end])) end++;
            var version = fp.UserAgent[start..end];
            Assert.False(string.IsNullOrEmpty(version));
            Assert.Contains($"v=\"{version}\"", fp.SecChUa);
        }
    }

    [Fact]
    public void ReportBlocked_ThenSuccess_UpdatesState()
    {
        var rotator = CreateRotator("chromium");
        rotator.ReportBlocked("example.com");
        rotator.ReportSuccess("example.com");
        rotator.ReportBlocked("other.example.com");
    }
}
