using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Woody.Configuration;
using Xunit;

namespace Woody.Tests;

/// <summary>
/// Live browser tests ported (generic, anonymized) from the host app's
/// anti-bot/CDP/profile scenarios, rewritten against the Woody API.
/// They launch a real browser and use the network, so they are skipped
/// unless WOODY_LIVE_BROWSER_TESTS=1. Optional env vars:
///   WOODY_EDGE_PATH              real Edge/Chrome executable (else Playwright Chromium)
///   WOODY_REAL_EDGE_PROFILE_DIR  existing Edge profile dir for the profile test
///                                 (the browser must be closed while it runs)
/// Set WOODY_LIVE_BROWSER_TESTS=1 in the environment, then run:
///   dotnet test --filter Category=LiveBrowser
/// </summary>
[Trait("Category", "LiveBrowser")]
public class StealthBrowserLiveTests
{
    private static string? ResolveEdgePath()
    {
        var fromEnv = Environment.GetEnvironmentVariable("WOODY_EDGE_PATH");
        if (!string.IsNullOrWhiteSpace(fromEnv)) return fromEnv;

        var known = new List<string>();
        if (OperatingSystem.IsWindows())
        {
            known.Add(@"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe");
            known.Add(@"C:\Program Files\Microsoft\Edge\Application\msedge.exe");
            known.Add(@"C:\Program Files\Google\Chrome\Application\chrome.exe");
            known.Add(@"C:\Program Files (x86)\Google\Chrome\Application\chrome.exe");
        }
        else if (OperatingSystem.IsMacOS())
        {
            known.Add("/Applications/Microsoft Edge.app/Contents/MacOS/Microsoft Edge");
            known.Add("/Applications/Google Chrome.app/Contents/MacOS/Google Chrome");
        }

        foreach (var candidate in known)
            if (File.Exists(candidate)) return candidate;

        var names = OperatingSystem.IsWindows()
            ? new[] { "msedge.exe", "chrome.exe" }
            : new[] { "microsoft-edge", "microsoft-edge-stable", "msedge", "google-chrome", "chromium", "chromium-browser" };
        var pathVar = Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (var rawDir in pathVar.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var dir = rawDir.Trim().Trim('"');
            foreach (var name in names)
            {
                var full = Path.Combine(dir, name);
                if (File.Exists(full)) return full;
            }
        }

        return null; // fall back to Playwright-managed Chromium
    }

    private static BrowserStealthOptions CreateLiveOptions(bool stealth = true)
    {
        var options = BrowserStealthOptions.CreateDefault();
        options.Enabled = stealth;
        var exe = ResolveEdgePath();
        if (!string.IsNullOrWhiteSpace(exe)) options.ExecutablePath = exe;
        return options;
    }

    [LiveFact]
    public async Task Check_WithStealth_Should_Hide_Automation_Leaks()
    {
        await using var browser = await StealthBrowser.LaunchAsync(CreateLiveOptions());
        var r = await browser.CheckAsync("https://example.com");

        Assert.Null(r.WebDriver);
        Assert.True(r.HasChromeRuntime);
        Assert.False(r.HasPlaywrightInit);
        Assert.Empty(r.CdcKeys);
        Assert.Contains("Chrome", r.UserAgent);
        Assert.DoesNotContain("Playwright", r.UserAgent);
        Assert.NotEmpty(r.Languages);
    }

    [LiveFact]
    public async Task Check_WithoutStealth_Should_Leave_WebDriver_Visible()
    {
        await using var browser = await StealthBrowser.LaunchAsync(CreateLiveOptions(stealth: false));
        var r = await browser.CheckAsync("https://example.com");

        // Contrast with the stealth run: Woody launch ignores --enable-automation,
        // so plain Chrome/Edge reports navigator.webdriver === false (property present).
        // The stealth init script hides it entirely (undefined -> null in CheckAsync).
        Assert.False(r.WebDriver,
            $"Plain launch should expose webdriver=false, got {r.WebDriver}.");
    }

    [LiveFact]
    public async Task Fingerprint_Diagnostics_Should_Not_Expose_Automation_Artifacts()
    {
        await using var browser = await StealthBrowser.LaunchAsync(CreateLiveOptions());
        var page = await browser.NewPageAsync("example.com");
        await page.GotoAsync("https://example.com");

        var webdriverIsTrue = await page.EvaluateAsync<bool>("() => navigator.webdriver === true");
        Assert.False(webdriverIsTrue);

        var plugins = await page.EvaluateAsync<int>("() => navigator.plugins.length");
        Assert.True(plugins >= 3, $"Expected >= 3 plugins, got {plugins}.");

        var hw = await page.EvaluateAsync<int?>("() => navigator.hardwareConcurrency || null");
        Assert.True(hw >= 2, $"Expected hardwareConcurrency >= 2, got {hw}.");

        var mem = await page.EvaluateAsync<double?>("() => navigator.deviceMemory === undefined ? null : navigator.deviceMemory");
        Assert.True(mem >= 4, $"Expected deviceMemory >= 4, got {mem}.");

        var webgl = await page.EvaluateAsync<string>(@"() => {
            const c = document.createElement('canvas');
            const gl = c.getContext('webgl') || c.getContext('experimental-webgl');
            if (!gl) return '';
            const ext = gl.getExtension('WEBGL_debug_renderer_info');
            const vendor = ext ? gl.getParameter(ext.UNMASKED_VENDOR_WEBGL) : gl.getParameter(gl.VENDOR);
            const renderer = ext ? gl.getParameter(ext.UNMASKED_RENDERER_WEBGL) : gl.getParameter(gl.RENDERER);
            return String(vendor) + ' | ' + String(renderer);
        }");
        Assert.True(
            !webgl.Contains("google", StringComparison.OrdinalIgnoreCase)
            && !webgl.Contains("angle", StringComparison.OrdinalIgnoreCase),
            $"WebGL vendor/renderer should be spoofed, got: {webgl}");
    }

    [LiveFact(180_000)]
    public async Task Stealth_Comparison_On_Antibot_Demo_Site()
    {
        await using var browser = await StealthBrowser.LaunchAsync(CreateLiveOptions());

        var fetch = await browser.FetchAsync("https://antibot.sannysoft.com/", waitMs: 2000);
        Assert.Equal(200, fetch.Status);
        Assert.False(string.IsNullOrWhiteSpace(fetch.Text));

        var check = await browser.CheckAsync("https://antibot.sannysoft.com/");
        Assert.Null(check.WebDriver);
        Assert.False(check.HasPlaywrightInit);
        Assert.Empty(check.CdcKeys);
    }

    [LiveFact(180_000)]
    public async Task Cdp_Should_Not_Be_Detectable_In_Main_Or_Worker()
    {
        await using var browser = await StealthBrowser.LaunchAsync(CreateLiveOptions());
        var page = await browser.NewPageAsync("example.com");
        await page.GotoAsync("https://example.com");

        var mainIsTrue = await page.EvaluateAsync<bool>("() => navigator.webdriver === true");
        Assert.False(mainIsTrue);

        var workerIsTrue = await page.EvaluateAsync<string>(@"() => new Promise((resolve) => {
            try {
                const src = 'postMessage(' + String(navigator.webdriver === true) + ')';
                const w = new Worker(URL.createObjectURL(new Blob([src], { type: 'text/javascript' })));
                w.onmessage = (e) => resolve(String(e.data));
                w.onerror = () => resolve('error');
                setTimeout(() => resolve('timeout'), 5000);
            } catch (e) { resolve('error'); }
        })");
        Assert.Equal("false", workerIsTrue);
    }

    [LiveFact(180_000)]
    public async Task Persistent_Profile_Should_Survive_Relaunch()
    {
        var dir = Path.Combine(Path.GetTempPath(), "woody-live-profile-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var first = CreateLiveOptions();
            first.UserDataDir = dir;
            await using (var b1 = await StealthBrowser.LaunchAsync(first))
            {
                var f1 = await b1.FetchAsync("https://example.com", waitMs: 500);
                Assert.Equal("Example Domain", f1.Title);
            }

            var second = CreateLiveOptions();
            second.UserDataDir = dir;
            await using (var b2 = await StealthBrowser.LaunchAsync(second))
            {
                var f2 = await b2.FetchAsync("https://example.com", waitMs: 500);
                Assert.Equal("Example Domain", f2.Title);
            }

            Assert.True(Directory.Exists(dir));
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* best-effort cleanup */ }
        }
    }

    [LiveFact(180_000, requireEdgeProfileDir: true)]
    public async Task Real_Edge_Profile_Directory_Should_Load_Page_When_Configured()
    {
        var profileDir = Environment.GetEnvironmentVariable("WOODY_REAL_EDGE_PROFILE_DIR")!;
        var options = CreateLiveOptions();
        options.UserDataDir = profileDir;
        await using var browser = await StealthBrowser.LaunchAsync(options);
        var fetch = await browser.FetchAsync("https://example.com", waitMs: 500);
        Assert.Equal("Example Domain", fetch.Title);
    }
}

/// <summary>
/// Fact skipped unless live browser tests are enabled via env
/// (WOODY_LIVE_BROWSER_TESTS=1; optionally also requires
/// WOODY_REAL_EDGE_PROFILE_DIR). Uses only FactAttribute.Skip, evaluated
/// at discovery time — no extra discoverer/reflection machinery, so the
/// test code stays trim/AOT-friendly apart from the xUnit host itself.
/// </summary>
internal sealed class LiveFactAttribute : FactAttribute
{
    public LiveFactAttribute(int timeoutMs = 120_000, bool requireEdgeProfileDir = false)
    {
        Timeout = timeoutMs;
        if (!string.Equals(Environment.GetEnvironmentVariable("WOODY_LIVE_BROWSER_TESTS"), "1", StringComparison.Ordinal))
            Skip = "Live browser tests disabled. Set WOODY_LIVE_BROWSER_TESTS=1 (requires network and a Playwright browser).";
        else if (requireEdgeProfileDir && string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("WOODY_REAL_EDGE_PROFILE_DIR")))
            Skip = "Set WOODY_REAL_EDGE_PROFILE_DIR to an existing Edge profile directory (browser closed) to run this test.";
    }
}
