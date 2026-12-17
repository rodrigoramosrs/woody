using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Playwright;
using Woody.Configuration;

namespace Woody.Fingerprint;

/// <summary>
/// Generates consistent browser fingerprints per host and applies them to a
/// page. Standalone version of the PentestAgent rotator: no host-app wiring,
/// delays and rotation are plain constructor arguments.
/// </summary>
public partial class FingerprintRotator
{
    private readonly ConcurrentDictionary<string, HostFingerprintState> _hostStates = new();
    private readonly BrowserStealthOptions _stealth;
    private readonly bool _enableRotation;
    private readonly TimeSpan _minDelay;
    private readonly TimeSpan _maxDelay;
    private readonly Random _random = new();

    private static readonly string[] ChromiumUas = new[]
    {
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36",
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0.0.0 Safari/537.36",
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/129.0.0.0 Safari/537.36",
        "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36",
        "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0.0.0 Safari/537.36",
        "Mozilla/5.0 (X11; Linux x86_64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36",
    };

    private static readonly string[] ChromiumSecChUa = new[]
    {
        "\"Google Chrome\";v=\"131\", \"Chromium\";v=\"131\", \"Not_A Brand\";v=\"24\"",
        "\"Google Chrome\";v=\"130\", \"Chromium\";v=\"130\", \"Not_A Brand\";v=\"24\"",
    };

    private static readonly Dictionary<string, string[]> BrowserUserAgents = new(StringComparer.OrdinalIgnoreCase)
    {
        ["msedge"] = new[]
        {
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36 Edg/131.0.0.0",
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0.0.0 Safari/537.36 Edg/130.0.0.0",
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/129.0.0.0 Safari/537.36 Edg/129.0.0.0",
        },
        ["chromium"] = ChromiumUas,
        ["chrome"] = ChromiumUas,
        ["firefox"] = new[]
        {
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64; rv:133.0) Gecko/20100101 Firefox/133.0",
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64; rv:132.0) Gecko/20100101 Firefox/132.0",
        },
        ["safari"] = new[]
        {
            "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/17.1 Safari/605.1.15",
            "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/17.0 Safari/605.1.15",
        },
    };

    private static readonly Dictionary<string, string[]> BrowserSecChUa = new(StringComparer.OrdinalIgnoreCase)
    {
        ["msedge"] = new[]
        {
            "\"Microsoft Edge\";v=\"131\", \"Chromium\";v=\"131\", \"Not_A Brand\";v=\"24\"",
            "\"Microsoft Edge\";v=\"130\", \"Chromium\";v=\"130\", \"Not_A Brand\";v=\"24\"",
        },
        ["chromium"] = ChromiumSecChUa,
        ["chrome"] = ChromiumSecChUa,
    };

    private static readonly string[] AllUserAgents = BrowserUserAgents.Values.SelectMany(x => x).ToArray();

    public FingerprintRotator(
        BrowserStealthOptions? stealth = null,
        bool enableRotation = true,
        TimeSpan? minRequestDelay = null,
        TimeSpan? maxRequestDelay = null)
    {
        _stealth = stealth ?? BrowserStealthOptions.CreateDefault();
        _enableRotation = enableRotation;
        _minDelay = minRequestDelay ?? TimeSpan.FromSeconds(2);
        _maxDelay = maxRequestDelay ?? TimeSpan.FromSeconds(8);
    }

    private string[] GetUserAgentsForBrowser(string? browserType)
        => browserType != null && BrowserUserAgents.TryGetValue(browserType, out var agents)
            ? agents
            : AllUserAgents;

    public Fingerprint GetDefaultFingerprint(string browserType)
        => BuildConsistentFingerprint(GetUserAgentsForBrowser(browserType)[0]);

    public async Task<Fingerprint> GetNextFingerprintAsync(string host, CancellationToken ct = default)
    {
        var state = _hostStates.GetOrAdd(host, _ => new HostFingerprintState());

        if (state.BlockedAt.HasValue && DateTime.UtcNow - state.BlockedAt.Value < TimeSpan.FromMinutes(10))
            await Task.Delay(_random.Next(5000, 15000), ct);

        // Reuse the fingerprint already issued for this host — consistency for the whole session.
        if (state.LastFingerprint != null)
        {
            state.RequestCount++;
            return state.LastFingerprint;
        }

        var uas = GetUserAgentsForBrowser(_stealth.Browser);
        var ua = _enableRotation ? uas[_random.Next(uas.Length)] : uas[0];
        var fingerprint = BuildConsistentFingerprint(ua);

        state.LastFingerprint = fingerprint;
        state.RequestCount++;
        return fingerprint;
    }

    private Fingerprint BuildConsistentFingerprint(string userAgent)
    {
        var isWindows = userAgent.Contains("Windows", StringComparison.OrdinalIgnoreCase);
        var isMac = userAgent.Contains("Macintosh", StringComparison.OrdinalIgnoreCase);
        var isAndroid = userAgent.Contains("Android", StringComparison.OrdinalIgnoreCase);
        var isEdge = userAgent.Contains("Edg/", StringComparison.OrdinalIgnoreCase);
        var isLinux = !isWindows && !isMac && !isAndroid && userAgent.Contains("Linux", StringComparison.OrdinalIgnoreCase);

        var platform = isWindows ? "\"Windows\""
            : isMac ? "\"macOS\""
            : isAndroid ? "\"Android\""
            : "\"Linux\"";

        var version = ExtractChromeMajorVersion(userAgent) ?? "131";

        var secChUa = isEdge
            ? $"\"Microsoft Edge\";v=\"{version}\", \"Chromium\";v=\"{version}\", \"Not_A Brand\";v=\"24\""
            : $"\"Google Chrome\";v=\"{version}\", \"Chromium\";v=\"{version}\", \"Not_A Brand\";v=\"24\"";

        var locale = string.IsNullOrWhiteSpace(_stealth.Locale) ? "pt-BR" : _stealth.Locale;
        var langPrefix = locale.Split('-')[0];
        var acceptLanguage = locale.StartsWith("en", StringComparison.OrdinalIgnoreCase)
            ? $"{locale},{langPrefix};q=0.9"
            : $"{locale},{langPrefix};q=0.9,en-US;q=0.8,en;q=0.7";

        int deviceMemory;
        int hardwareConcurrency;
        if (isAndroid) { deviceMemory = _random.Next(4, 7); hardwareConcurrency = _random.Next(6, 9); }
        else if (isMac) { deviceMemory = _random.Next(8, 17); hardwareConcurrency = _random.Next(8, 13); }
        else if (isLinux) { deviceMemory = _random.Next(4, 9); hardwareConcurrency = _random.Next(4, 9); }
        else { deviceMemory = _random.Next(8, 17); hardwareConcurrency = _random.Next(4, 13); }

        var minMs = (int)_minDelay.TotalMilliseconds;
        var maxMs = (int)_maxDelay.TotalMilliseconds;
        if (maxMs <= minMs) maxMs = minMs + 1;

        return new Fingerprint
        {
            UserAgent = userAgent,
            AcceptLanguage = acceptLanguage,
            SecChUa = secChUa,
            SecChUaMobile = isAndroid ? "?1" : "?0",
            SecChUaPlatform = platform,
            ViewportWidth = _stealth.Viewport?.Width ?? 1920,
            ViewportHeight = _stealth.Viewport?.Height ?? 1080,
            TimezoneOffset = -180,
            DeviceMemory = deviceMemory,
            HardwareConcurrency = hardwareConcurrency,
            RequestDelayMs = _random.Next(minMs, maxMs)
        };
    }

    [GeneratedRegex(@"Chrome/(\d+)")]
    private static partial Regex ChromeVersionRegex();

    private static string? ExtractChromeMajorVersion(string userAgent)
    {
        var m = ChromeVersionRegex().Match(userAgent);
        return m.Success ? m.Groups[1].Value : null;
    }

    public async Task ApplyToBrowserAsync(IPage page, Fingerprint fingerprint, CancellationToken ct = default)
    {
        try
        {
            await page.SetViewportSizeAsync(fingerprint.ViewportWidth, fingerprint.ViewportHeight);

            // Languages array WITHOUT q-values ('en;q=0.5' was invalid there).
            var langs = fingerprint.AcceptLanguage
                .Split(',')
                .Select(l => l.Split(';')[0].Trim())
                .Where(l => !string.IsNullOrEmpty(l))
                .ToArray();
            var langsJs = string.Join("', '", langs);

            await page.AddInitScriptAsync($@"
                Object.defineProperty(navigator, 'language', {{
                    get: () => '{langs[0]}', configurable: true
                }});
                Object.defineProperty(navigator, 'languages', {{
                    get: () => ['{langsJs}'], configurable: true
                }});
                Object.defineProperty(navigator, 'deviceMemory', {{
                    get: () => {fingerprint.DeviceMemory}, configurable: true
                }});
                Object.defineProperty(navigator, 'hardwareConcurrency', {{
                    get: () => {fingerprint.HardwareConcurrency}, configurable: true
                }});
                Object.defineProperty(navigator, 'platform', {{
                    get: () => '{fingerprint.SecChUaPlatform.Trim('"')}', configurable: true
                }});
            ");

            // Do NOT override Sec-CH-UA / Accept-Language via extra headers: the real
            // browser sends client hints coherent with its real UA; overriding creates
            // UA<->Sec-CH-UA<->platform mismatches detectable by anti-bot.
        }
        catch (Exception)
        {
            // Applying the fingerprint is best-effort; a failed override must not break the session.
        }
    }

    public void ReportBlocked(string host)
    {
        var state = _hostStates.GetOrAdd(host, _ => new HostFingerprintState());
        state.BlockCount++;
        state.BlockedAt = DateTime.UtcNow;
        state.ConsecutiveBlocks++;
    }

    public void ReportSuccess(string host)
    {
        var state = _hostStates.GetOrAdd(host, _ => new HostFingerprintState());
        state.ConsecutiveBlocks = 0;
        state.SuccessCount++;
    }
}
