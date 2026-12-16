using System.Collections.Generic;

namespace Woody.Configuration;

public record StealthViewport(int Width, int Height);

/// <summary>
/// Options for a stealth Playwright browser session.
/// <see cref="CreateDefault"/> mirrors the defaults used by the standalone
/// CLI/MCP fronts; library consumers can bind their own configuration
/// section (e.g. "BrowserStealth") to this type.
/// </summary>
public class BrowserStealthOptions
{
    public bool Enabled { get; set; }
    public bool Headless { get; set; } = true;
    public string? Browser { get; set; }
    public string? ExecutablePath { get; set; }
    public string? UserAgent { get; set; }
    /// <summary>
    /// Proxy server URL (e.g. http://proxy:8080 or socks5://127.0.0.1:1080).
    /// Passed to Playwright via launch options Proxy.
    /// </summary>
    public string? ProxyServer { get; set; }
    /// <summary>Username for proxy authentication (optional). Prefer environment/secret stores over config files.</summary>
    public string? ProxyUsername { get; set; }
    /// <summary>Password for proxy authentication (optional). Prefer environment/secret stores over config files.</summary>
    public string? ProxyPassword { get; set; }
    public string? Locale { get; set; }
    public string? TimeZoneId { get; set; }
    public StealthViewport? Viewport { get; set; }
    public int MinActionDelayMs { get; set; }
    public int MaxActionDelayMs { get; set; }
    public bool SimulateKeystrokes { get; set; }
    public bool HumanizedScroll { get; set; }
    /// <summary>
    /// Persistent user-data directory for Chromium/Edge/Chrome.
    /// When set, the browser launches with the given profile
    /// (cookies/logins/extensions). The browser must be closed beforehand.
    /// </summary>
    public string? UserDataDir { get; set; }
    public List<string> ExtraChromiumArgs { get; set; } = new();

    /// <summary>Stealth-enabled defaults used by the CLI and MCP fronts.</summary>
    public static BrowserStealthOptions CreateDefault() => new()
    {
        Enabled = true,
        Headless = true,
        Browser = "chromium",
        Locale = "pt-BR",
        TimeZoneId = "America/Sao_Paulo",
        Viewport = new StealthViewport(1920, 1080),
        MinActionDelayMs = 200,
        MaxActionDelayMs = 1200,
        SimulateKeystrokes = true,
        HumanizedScroll = true,
        ExtraChromiumArgs = new List<string>
        {
            "--disable-blink-features=AutomationControlled",
            "--window-size=1920,1080"
        }
    };
}
