using System;
using System.ComponentModel;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;
using Woody.Configuration;
using Woody.Stealth;

namespace Woody.Mcp;

/// <summary>
/// MCP tools over the standalone <see cref="StealthBrowser"/> core:
/// stealth fetch, automation-leak check, screenshot and the raw init script.
/// </summary>
[McpServerToolType, Description("Playwright stealth browser tools: fetch pages, audit automation leaks, screenshot, and get the stealth init script.")]
public class WoodyTools
{
    private readonly ILogger<WoodyTools> _logger;

    public WoodyTools(ILogger<WoodyTools> logger)
    {
        _logger = logger;
    }

    private static BrowserStealthOptions CreateOptions(
        bool headless, string? browser, string? executablePath, string? userAgent)
    {
        var options = BrowserStealthOptions.CreateDefault();
        options.Headless = headless;
        if (!string.IsNullOrWhiteSpace(browser)) options.Browser = browser;
        if (!string.IsNullOrWhiteSpace(executablePath)) options.ExecutablePath = executablePath;
        if (!string.IsNullOrWhiteSpace(userAgent)) options.UserAgent = userAgent;
        return options;
    }

    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    [McpServerTool(Name = "woody_fetch"),
     Description("Navigate to a URL with a stealth browser and return final URL, status, title and body text (JSON).")]
    public async Task<string> FetchAsync(
        [Description("URL to fetch (https://example.com)")] string url,
        [Description("Run headless (default true)")] bool headless = true,
        [Description("Extra wait after load in ms (default 1500)")] int waitMs = 1500,
        [Description("Navigation timeout in ms (default 30000)")] int timeoutMs = 30000,
        CancellationToken ct = default)
    {
        await using var browser = await StealthBrowser.LaunchAsync(CreateOptions(headless, null, null, null), ct: ct);
        var result = await browser.FetchAsync(url, waitMs, timeoutMs, ct);
        return JsonSerializer.Serialize(result, JsonOpts);
    }

    [McpServerTool(Name = "woody_check"),
     Description("Load a URL in a stealth browser and report automation-leak signals visible to JS: navigator.webdriver, window.chrome runtime, Playwright init traces, cdc_* keys, UA/platform/languages/hardware signals (JSON).")]
    public async Task<string> CheckAsync(
        [Description("URL to check")] string url,
        [Description("Run headless (default true)")] bool headless = true,
        [Description("Navigation timeout in ms (default 30000)")] int timeoutMs = 30000,
        [Description("Browser: chromium|chrome|msedge|firefox|webkit")] string? browser = null,
        [Description("Absolute path to a real Edge/Chrome executable")] string? executablePath = null,
        CancellationToken ct = default)
    {
        _logger.LogInformation("woody_check {Url}", url);
        await using var session = await StealthBrowser.LaunchAsync(CreateOptions(headless, browser, executablePath, null), ct: ct);
        var result = await session.CheckAsync(url, timeoutMs, ct);
        return JsonSerializer.Serialize(result, JsonOpts);
    }

    [McpServerTool(Name = "woody_screenshot"),
     Description("Navigate to a URL with a stealth browser and save a PNG screenshot to outputPath. Returns the saved path and size.")]
    public async Task<string> ScreenshotAsync(
        [Description("URL to screenshot")] string url,
        [Description("Output PNG path")] string outputPath,
        [Description("Capture the full page (default false)")] bool fullPage = false,
        [Description("Run headless (default true)")] bool headless = true,
        CancellationToken ct = default)
    {
        await using var session = await StealthBrowser.LaunchAsync(CreateOptions(headless, null, null, null), ct: ct);
        await session.ScreenshotAsync(url, outputPath, fullPage, 30000, ct);
        var size = new FileInfo(outputPath).Length;
        return $"saved {outputPath} ({size} bytes)";
    }

    [McpServerTool(Name = "woody_stealth_script"),
     Description("Return the stealth init script Woody injects into every page via AddInitScript (webdriver hiding, CDP/Playwright leak removal, navigator/WebGL spoofing).")]
    public Task<string> StealthScriptAsync(CancellationToken ct = default)
    {
        return Task.FromResult(StealthScripts.InitScript);
    }
}
