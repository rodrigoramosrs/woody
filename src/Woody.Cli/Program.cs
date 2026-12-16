using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Woody;
using Woody.Configuration;
using Woody.Stealth;

namespace Woody.Cli;

public static class Program
{
    private const string Version = "1.0.0";

    public static async Task<int> Main(string[] args)
    {
        if (args.Length == 0 || args[0] is "--help" or "-h" or "help")
        {
            PrintHelp();
            return args.Length == 0 ? 1 : 0;
        }

        if (args[0] is "--version" or "-v" or "version")
        {
            Console.WriteLine($"woody {Version}");
            return 0;
        }

        var command = args[0].ToLowerInvariant();
        var rest = new List<string>(args[1..]);

        try
        {
            return command switch
            {
                "fetch" => await FetchAsync(rest),
                "check" => await CheckAsync(rest),
                "screenshot" => await ScreenshotAsync(rest),
                "stealth-script" => PrintStealthScript(),
                _ => UnknownCommand(command),
            };
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"error: {ex.Message}");
            return 1;
        }
    }

    private static int UnknownCommand(string command)
    {
        Console.Error.WriteLine($"unknown command: {command}");
        PrintHelp();
        return 1;
    }

    private static int PrintStealthScript()
    {
        Console.WriteLine(StealthScripts.InitScript);
        return 0;
    }

    private static async Task<int> FetchAsync(List<string> args)
    {
        var (url, options, flags) = ParseCommon(args);
        await using var browser = await StealthBrowser.LaunchAsync(options);
        var result = await browser.FetchAsync(url, flags.WaitMs, flags.TimeoutMs);
        if (flags.Json)
        {
            Console.WriteLine(JsonSerializer.Serialize(result, JsonOpts));
        }
        else
        {
            Console.WriteLine($"URL:    {result.FinalUrl}");
            Console.WriteLine($"Status: {result.Status}");
            Console.WriteLine($"Title:  {result.Title}");
            Console.WriteLine();
            Console.WriteLine(result.Text);
        }
        return 0;
    }

    private static async Task<int> CheckAsync(List<string> args)
    {
        var (url, options, flags) = ParseCommon(args);
        await using var browser = await StealthBrowser.LaunchAsync(options);
        var result = await browser.CheckAsync(url, flags.TimeoutMs);
        if (flags.Json)
        {
            Console.WriteLine(JsonSerializer.Serialize(result, JsonOpts));
        }
        else
        {
            Console.WriteLine($"URL:               {result.Url}");
            Console.WriteLine($"navigator.webdriver: {(result.WebDriver.HasValue ? result.WebDriver.Value.ToString().ToLowerInvariant() : "(absent)")}");
            Console.WriteLine($"window.chrome.rt:  {result.HasChromeRuntime}");
            Console.WriteLine($"__pwInitScripts:   {result.HasPlaywrightInit}");
            Console.WriteLine($"cdc_* keys:        {(result.CdcKeys.Length == 0 ? "(none)" : string.Join(", ", result.CdcKeys))}");
            Console.WriteLine($"User-Agent:        {result.UserAgent}");
            Console.WriteLine($"Platform:          {result.Platform}");
            Console.WriteLine($"Languages:         {string.Join(", ", result.Languages)}");
            Console.WriteLine($"deviceMemory:      {result.DeviceMemory}");
            Console.WriteLine($"hardwareConcurrency: {result.HardwareConcurrency}");
            Console.WriteLine($"plugins.length:    {result.PluginsLength}");
        }
        return 0;
    }

    private static async Task<int> ScreenshotAsync(List<string> args)
    {
        var output = TakeValue(args, "-o", "--output") ?? "woody.png";
        var (url, options, flags) = ParseCommon(args);
        await using var browser = await StealthBrowser.LaunchAsync(options);
        await browser.ScreenshotAsync(url, output, flags.FullPage, flags.TimeoutMs);
        Console.WriteLine(output);
        return 0;
    }

    private sealed record Flags(bool Json, bool FullPage, int WaitMs, int TimeoutMs);

    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    private static (string Url, BrowserStealthOptions Options, Flags Flags) ParseCommon(List<string> args)
    {
        var options = BrowserStealthOptions.CreateDefault();
        var json = false;
        var fullPage = false;
        var waitMs = 1500;
        var timeoutMs = 30000;
        string? url = null;

        for (var i = 0; i < args.Count; i++)
        {
            var a = args[i];
            string Value(string flag)
            {
                if (i + 1 >= args.Count) throw new ArgumentException($"missing value for {flag}");
                return args[++i];
            }

            switch (a)
            {
                case "--json": json = true; break;
                case "--headed": options.Headless = false; break;
                case "--headless": options.Headless = true; break;
                case "--no-stealth": options.Enabled = false; break;
                case "--full-page": fullPage = true; break;
                case "--browser": options.Browser = Value(a); break;
                case "--executable-path": options.ExecutablePath = Value(a); break;
                case "--user-agent": options.UserAgent = Value(a); break;
                case "--locale": options.Locale = Value(a); break;
                case "--timezone": options.TimeZoneId = Value(a); break;
                case "--proxy": options.ProxyServer = Value(a); break;
                case "--proxy-username": options.ProxyUsername = Value(a); break;
                case "--proxy-password": options.ProxyPassword = Value(a); break;
                case "--user-data-dir": options.UserDataDir = Value(a); break;
                case "--wait-ms": waitMs = int.Parse(Value(a)); break;
                case "--timeout-ms": timeoutMs = int.Parse(Value(a)); break;
                case "-o":
                case "--output":
                    // value already consumed by ScreenshotAsync via TakeValue; skip here too
                    if (i + 1 < args.Count) i++;
                    break;
                default:
                    if (a.StartsWith("-", StringComparison.Ordinal))
                        throw new ArgumentException($"unknown option: {a}");
                    url ??= a;
                    break;
            }
        }

        if (string.IsNullOrWhiteSpace(url))
            throw new ArgumentException("missing URL");
        if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            && !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            url = "https://" + url;

        return (url, options, new Flags(json, fullPage, waitMs, timeoutMs));
    }

    private static string? TakeValue(List<string> args, params string[] flags)
    {
        for (var i = 0; i < args.Count - 1; i++)
            if (flags.Contains(args[i]))
                return args[i + 1];
        return null;
    }

    private static void PrintHelp()
    {
        Console.WriteLine($"""
        woody {Version} - Playwright stealth browser (library-grade stealth, standalone CLI)

        Usage:
          woody fetch <url> [options]
          woody check <url> [options]
          woody screenshot <url> -o <file.png> [options]
          woody stealth-script

        Commands:
          fetch           Navigate with stealth and print title + body text
          check           Report automation-leak signals (webdriver, CDP/Playwright traces)
          screenshot      Save a PNG screenshot
          stealth-script  Print the init script injected into every page

        Options:
          --json                  Machine-readable (JSON) output
          --headed                Show the browser window (default: headless)
          --no-stealth            Disable stealth injection (plain Playwright)
          --browser <name>        chromium (default) | chrome | msedge | firefox | webkit
          --executable-path <p>   Absolute path to a real Edge/Chrome executable
          --user-agent <ua>       Override the user agent
          --locale <locale>       e.g. pt-BR, en-US
          --timezone <tz>         e.g. America/Sao_Paulo
          --proxy <url>           e.g. http://proxy:8080 or socks5://127.0.0.1:1080
          --proxy-username <u>    Proxy username
          --proxy-password <p>    Proxy password (prefer env/secret stores)
          --user-data-dir <dir>   Persistent Chromium profile directory
          --wait-ms <n>           Extra wait after load for fetch (default 1500)
          --timeout-ms <n>        Navigation timeout (default 30000)
          --full-page             Screenshot: full page instead of viewport
          -o, --output <file>     Screenshot output file (default woody.png)

        Examples:
          woody fetch https://example.com
          woody check https://example.com --json
          woody screenshot https://example.com -o example.png --full-page
          woody fetch https://example.com --browser msedge --executable-path "C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"

        Library and MCP server: see README.md (Woody library, Woody.Mcp stdio server).
        """);
    }
}
