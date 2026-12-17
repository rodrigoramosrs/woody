using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Playwright;
using Woody.Configuration;
using Woody.Fingerprint;
using Woody.Stealth;

namespace Woody;

/// <summary>Result of a stealth fetch (navigate and read title/text).</summary>
public sealed record StealthFetchResult(string Url, string FinalUrl, int? Status, string Title, string Text);

/// <summary>Automation-leak signals observed on a page.</summary>
public sealed record AutomationCheckResult(
    string Url,
    bool? WebDriver,
    bool HasChromeRuntime,
    bool HasPlaywrightInit,
    string[] CdcKeys,
    string UserAgent,
    string Platform,
    string[] Languages,
    double? DeviceMemory,
    int? HardwareConcurrency,
    int? PluginsLength);

/// <summary>
/// Standalone stealth browser session. One instance == one Playwright +
/// browser + context. Unlike the PentestAgent host (pools, sessions, auth),
/// this is the minimal reusable core shared by the Woody CLI and MCP server.
/// </summary>
public sealed class StealthBrowser : IAsyncDisposable
{
    private readonly IPlaywright _playwright;
    private readonly IBrowser? _browser;
    private readonly IBrowserContext _context;
    private readonly BrowserStealthOptions _options;
    private readonly FingerprintRotator _rotator;
    private bool _disposed;

    public BrowserStealthOptions Options => _options;
    public FingerprintRotator Rotator => _rotator;

    private StealthBrowser(
        IPlaywright playwright,
        IBrowser? browser,
        IBrowserContext context,
        BrowserStealthOptions options,
        FingerprintRotator rotator)
    {
        _playwright = playwright;
        _browser = browser;
        _context = context;
        _options = options;
        _rotator = rotator;
    }

    /// <summary>
    /// Launches a stealth session. With <paramref name="options"/> null it uses
    /// <see cref="BrowserStealthOptions.CreateDefault"/> (stealth on, headless).
    /// When an explicit executable path (real Edge/Chrome) is set and no user
    /// agent is configured, the browser's genuine UA is kept so UA, TLS
    /// fingerprint and client hints stay coherent.
    /// </summary>
    public static async Task<StealthBrowser> LaunchAsync(
        BrowserStealthOptions? options = null,
        FingerprintRotator? rotator = null,
        CancellationToken ct = default)
    {
        var opts = options ?? BrowserStealthOptions.CreateDefault();
        var fpRotator = rotator ?? new FingerprintRotator(opts);
        EnsureDriverSearchPath();
        var playwright = await Playwright.CreateAsync();

        var browserTypeName = (opts.Browser ?? "chromium").Trim().ToLowerInvariant();
        var browserType = browserTypeName switch
        {
            "firefox" => playwright.Firefox,
            "webkit" => playwright.Webkit,
            _ => playwright.Chromium
        };

        var args = new List<string>(opts.ExtraChromiumArgs ?? new List<string>());
        if (!args.Any(a => a.Contains("AutomationControlled", StringComparison.OrdinalIgnoreCase)))
            args.Add("--disable-blink-features=AutomationControlled");

        Proxy? proxy = !string.IsNullOrEmpty(opts.ProxyServer)
            ? new Proxy { Server = opts.ProxyServer!, Username = opts.ProxyUsername, Password = opts.ProxyPassword }
            : null;

        var userAgent = !string.IsNullOrEmpty(opts.UserAgent) ? opts.UserAgent : null;
        ViewportSize? viewport = opts.Viewport != null
            ? new ViewportSize { Width = opts.Viewport.Width, Height = opts.Viewport.Height }
            : null;

        IBrowser? browser = null;
        IBrowserContext context;

        var usePersistent = browserTypeName != "firefox" && browserTypeName != "webkit"
            && !string.IsNullOrEmpty(opts.UserDataDir);

        if (usePersistent)
        {
            var launchOpts = new BrowserTypeLaunchPersistentContextOptions
            {
                IgnoreHTTPSErrors = true,
                Headless = opts.Headless,
                IgnoreDefaultArgs = new[] { "--enable-automation" },
                Args = args.ToArray(),
                UserAgent = userAgent,
                ViewportSize = viewport,
                Locale = opts.Locale,
                TimezoneId = opts.TimeZoneId,
                Proxy = proxy,
            };
            ApplyChannelOrExecutable(launchOpts, browserTypeName, opts);
            context = await browserType.LaunchPersistentContextAsync(opts.UserDataDir!, launchOpts);
        }
        else
        {
            var launchOpts = new BrowserTypeLaunchOptions
            {
                Headless = opts.Headless,
                IgnoreDefaultArgs = new[] { "--enable-automation" },
                Args = args.ToArray(),
            };
            ApplyChannelOrExecutable(launchOpts, browserTypeName, opts);
            if (proxy != null) launchOpts.Proxy = proxy;
            browser = await browserType.LaunchAsync(launchOpts);
            context = await browser.NewContextAsync(new BrowserNewContextOptions
            {
                IgnoreHTTPSErrors = true,
                UserAgent = userAgent,
                ViewportSize = viewport,
                Locale = opts.Locale,
                TimezoneId = opts.TimeZoneId,
                Proxy = proxy,
            });
        }

        // Context-level stealth applies to ALL pages (incl. popups) before any page script runs.
        if (opts.Enabled)
        {
            try { await context.AddInitScriptAsync(StealthScripts.InitScript); }
            catch (Exception) { /* init-script injection is best-effort at launch */ }
        }

        return new StealthBrowser(playwright, browser, context, opts, fpRotator);
    }

    // Playwright's driver discovery misresolves in single-file/trimmed publishes
    // (Microsoft.Playwright.dll is embedded, so Assembly.Location/CodeBase are
    // unavailable and its fallback derives the wrong directory). Point it at the
    // app base directory when the complete .playwright driver folder sits there
    // (the standard Playwright publish layout), via its supported env override.
    private static void EnsureDriverSearchPath()
    {
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("PLAYWRIGHT_DRIVER_SEARCH_PATH"))) return;
        var baseDir = AppContext.BaseDirectory;
        if (!string.IsNullOrEmpty(baseDir) && File.Exists(Path.Combine(baseDir, ".playwright", "package", "cli.js")))
            Environment.SetEnvironmentVariable("PLAYWRIGHT_DRIVER_SEARCH_PATH", baseDir);
    }

    private static void ApplyChannelOrExecutable(
        BrowserTypeLaunchPersistentContextOptions launchOpts, string browserTypeName, BrowserStealthOptions opts)
    {
        if (!string.IsNullOrEmpty(opts.ExecutablePath)) launchOpts.ExecutablePath = opts.ExecutablePath;
        else if (browserTypeName == "msedge") launchOpts.Channel = "msedge";
        else if (browserTypeName == "chrome") launchOpts.Channel = "chrome";
    }

    private static void ApplyChannelOrExecutable(
        BrowserTypeLaunchOptions launchOpts, string browserTypeName, BrowserStealthOptions opts)
    {
        if (!string.IsNullOrEmpty(opts.ExecutablePath)) launchOpts.ExecutablePath = opts.ExecutablePath;
        else if (browserTypeName == "msedge") launchOpts.Channel = "msedge";
        else if (browserTypeName == "chrome") launchOpts.Channel = "chrome";
    }

    /// <summary>Creates a page with this host's consistent fingerprint applied (before navigation).</summary>
    public async Task<IPage> NewPageAsync(string? host = null, CancellationToken ct = default)
    {
        var page = await _context.NewPageAsync();
        if (_options.Enabled)
        {
            var fp = host != null
                ? await _rotator.GetNextFingerprintAsync(host, ct)
                : _rotator.GetDefaultFingerprint(_options.Browser ?? "chromium");
            await _rotator.ApplyToBrowserAsync(page, fp, ct);
        }
        return page;
    }

    private static string HostOf(string url)
    {
        try { return new Uri(url).Host; } catch { return url; }
    }

    /// <summary>Navigates (stealth page underneath) and returns final URL, status, title and body text.</summary>
    public async Task<StealthFetchResult> FetchAsync(string url, int waitMs = 1500, int timeoutMs = 30000, CancellationToken ct = default)
    {
        var page = await NewPageAsync(HostOf(url), ct);
        page.SetDefaultTimeout(timeoutMs);
        var response = await page.GotoAsync(url, new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded, Timeout = timeoutMs });
        if (waitMs > 0) await Task.Delay(waitMs, ct);

        var title = await page.TitleAsync().ConfigureAwait(false);
        var text = "";
        try { text = await page.InnerTextAsync("body"); } catch (Exception) { /* body may be absent on error pages */ }

        return new StealthFetchResult(url, page.Url, response?.Status, title ?? "", text ?? "");
    }

    /// <summary>Loads the page and reports automation-leak signals visible to JS.</summary>
    public async Task<AutomationCheckResult> CheckAsync(string url, int timeoutMs = 30000, CancellationToken ct = default)
    {
        var page = await NewPageAsync(HostOf(url), ct);
        page.SetDefaultTimeout(timeoutMs);
        await page.GotoAsync(url, new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded, Timeout = timeoutMs });

        var json = await page.EvaluateAsync<string>(@"() => JSON.stringify({
            webdriver: (navigator.webdriver === undefined ? null : navigator.webdriver),
            hasChromeRuntime: !!(window.chrome && window.chrome.runtime),
            hasPlaywrightInit: '__pwInitScripts' in window,
            cdcKeys: Object.keys(window).filter(k => k.startsWith('cdc_')),
            userAgent: navigator.userAgent,
            platform: navigator.platform,
            languages: navigator.languages ? Array.from(navigator.languages) : [],
            deviceMemory: (navigator.deviceMemory === undefined ? null : navigator.deviceMemory),
            hardwareConcurrency: navigator.hardwareConcurrency || null,
            pluginsLength: navigator.plugins ? navigator.plugins.length : null
        })");

        using var doc = JsonDocument.Parse(json);
        var r = doc.RootElement;
        bool? webdriver = r.GetProperty("webdriver").ValueKind == JsonValueKind.Null ? null : r.GetProperty("webdriver").GetBoolean();
        var cdc = r.GetProperty("cdcKeys").EnumerateArray().Select(e => e.GetString() ?? "").ToArray();
        var langs = r.GetProperty("languages").EnumerateArray().Select(e => e.GetString() ?? "").ToArray();
        double? mem = r.GetProperty("deviceMemory").ValueKind == JsonValueKind.Null ? null : r.GetProperty("deviceMemory").GetDouble();
        int? hw = r.GetProperty("hardwareConcurrency").ValueKind == JsonValueKind.Null ? null : r.GetProperty("hardwareConcurrency").GetInt32();
        int? plugins = r.GetProperty("pluginsLength").ValueKind == JsonValueKind.Null ? null : r.GetProperty("pluginsLength").GetInt32();

        return new AutomationCheckResult(
            page.Url,
            webdriver,
            r.GetProperty("hasChromeRuntime").GetBoolean(),
            r.GetProperty("hasPlaywrightInit").GetBoolean(),
            cdc,
            r.GetProperty("userAgent").GetString() ?? "",
            r.GetProperty("platform").GetString() ?? "",
            langs,
            mem,
            hw,
            plugins);
    }

    /// <summary>Navigates and saves a screenshot (PNG) to <paramref name="path"/>.</summary>
    public async Task ScreenshotAsync(string url, string path, bool fullPage = false, int timeoutMs = 30000, CancellationToken ct = default)
    {
        var page = await NewPageAsync(HostOf(url), ct);
        page.SetDefaultTimeout(timeoutMs);
        await page.GotoAsync(url, new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded, Timeout = timeoutMs });
        await page.ScreenshotAsync(new PageScreenshotOptions { Path = path, FullPage = fullPage });
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;
        try { await _context.CloseAsync(); } catch (Exception) { }
        if (_browser != null) { try { await _browser.CloseAsync(); } catch (Exception) { } }
        _playwright.Dispose();
    }
}
