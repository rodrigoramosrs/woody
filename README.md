# Woody

[![NuGet](https://img.shields.io/nuget/v/Woody)](https://www.nuget.org/packages/Woody) [![GitHub release](https://img.shields.io/github/v/release/rodrigoramosrs/woody)](https://github.com/rodrigoramosrs/woody/releases/latest) [![CI](https://img.shields.io/github/actions/workflow/status/rodrigoramosrs/woody/ci.yml)](https://github.com/rodrigoramosrs/woody/actions/workflows/ci.yml) ![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4) ![Platforms](https://img.shields.io/badge/platforms-Windows%20%7C%20Linux%20%7C%20macOS-informational) ![Signed](https://img.shields.io/badge/binaries-Authenticode%20signed-brightgreen)

**English** · [Português (Brasil)](README.pt-BR.md) · [NuGet publishing](docs/nuget-publishing.md)

Playwright stealth browser for .NET — a standalone browser front end with advanced stealth mode, extracted from a penetration-testing agent. Woody hides automation fingerprints (navigator.webdriver, CDP/Playwright leaks, cdc_* vars), spoofs navigator/WebGL properties consistently, rotates coherent browser fingerprints per host, and offers humanized actions (Bézier mouse movement, char-by-char typing, stepped scrolling).

Available as a **library** (`Woody`), a **standalone CLI** (`Woody.Cli`) and an **MCP server** (`Woody.Mcp`, stdio).

## Structure

| Project | Responsibility |
|---|---|
| `src/Woody` (library) | `Stealth/StealthScripts` (init script), `HumanizedActions`, `Configuration/BrowserStealthOptions`, `Fingerprint/FingerprintRotator`, `StealthBrowser` session core (launch/context/fetch/check/screenshot) |
| `src/Woody.Cli` | Standalone command-line front end over the library (`fetch`, `check`, `screenshot`, `stealth-script`) |
| `src/Woody.Mcp` | MCP stdio server exposing the same core as tools (`woody_fetch`, `woody_check`, `woody_screenshot`, `woody_stealth_script`) |
| `src/Woody.Tests` | Unit tests (stealth script contents, options, fingerprint consistency) |

## Library usage

```csharp
using Woody;
using Woody.Configuration;

// Standalone one-shot fetch with stealth defaults (headless):
await using var browser = await StealthBrowser.LaunchAsync();
var page = await browser.FetchAsync("https://example.com");
Console.WriteLine(page.Title);

// Automation-leak audit:
var check = await browser.CheckAsync("https://example.com");
Console.WriteLine(check.WebDriver); // false/absent when stealth is on

// Advanced use: your own launch options bound from configuration.
var options = BrowserStealthOptions.CreateDefault();
options.Browser = "msedge";
options.ExecutablePath = @"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"; // real Edge: genuine UA/TLS coherence
await using var session = await StealthBrowser.LaunchAsync(options);
var p = await session.NewPageAsync("example.com");
await p.GotoAsync("https://example.com");
await p.ClickHumanizedAsync(p.GetByText("More information"));
```

When an explicit executable path (real Edge/Chrome) is set and no user agent is configured, Woody keeps the browser genuine UA so UA, TLS fingerprint and client hints stay coherent.

Host applications can also consume only the building blocks: inject `StealthScripts.InitScript` via `AddInitScriptAsync`, use the `HumanizedActions` extensions, and/or drive `FingerprintRotator` per host.

## CLI usage

```bash
dotnet run --project src/Woody.Cli -- fetch https://example.com
dotnet run --project src/Woody.Cli -- check https://example.com --json
dotnet run --project src/Woody.Cli -- screenshot https://example.com -o example.png --full-page
dotnet run --project src/Woody.Cli -- stealth-script
```

Options: `--json`, `--headed`, `--no-stealth`, `--browser <chromium|chrome|msedge|firefox|webkit>`, `--executable-path <path>`, `--user-agent`, `--locale`, `--timezone`, `--proxy`, `--proxy-username`, `--proxy-password`, `--user-data-dir`, `--wait-ms`, `--timeout-ms`, `--full-page`, `-o/--output`. Run with `--help` for details. Playwright browsers are required (`pwsh bin/Debug/net10.0/playwright.ps1 install chromium`) or use a real Edge/Chrome via `--executable-path`.

## MCP server usage

Build and run the stdio server, then point any MCP client at it:

```bash
dotnet run --project src/Woody.Mcp
```

Tools: `woody_fetch` (URL → final URL/status/title/body text as JSON), `woody_check` (automation-leak signals as JSON), `woody_screenshot` (URL + output path → saved PNG), `woody_stealth_script` (the init script text).

MCP client config example:

```json
{
  "mcpServers": {
    "woody": {
      "command": "dotnet",
      "args": ["run", "--project", "C:/path/to/woody/src/Woody.Mcp"]
    }
  }
}
```

## NuGet

Install the library package:

```bash
dotnet add package Woody
```

Requires a Playwright browser binary at runtime (pwsh playwright.ps1 install) or a real Edge/Chrome via ExecutablePath/--executable-path.

## Build & test

```bash
dotnet build Woody.slnx
dotnet test Woody.slnx
```

## Publishing for any platform (trimmed / NativeAOT)

Woody runs on Windows, Linux and macOS. Publish on (or CI-build for) the
target OS/RID — NativeAOT cannot cross-compile between operating systems:

```
dotnet publish src/Woody.Cli -c Release -r win-x64 --self-contained -p:PublishTrimmed=true -p:PublishSingleFile=true -o out/win-x64
dotnet publish src/Woody.Cli -c Release -r linux-x64 --self-contained -p:PublishTrimmed=true -p:PublishSingleFile=true -o out/linux-x64
```

In a single-file publish the Playwright driver node binary is bundled into
the exe instead of copied loose, so place the complete `.playwright`
folder from a normal multi-file publish of the same RID next to the exe:

```
dotnet publish src/Woody.Cli -c Release -r win-x64 --self-contained -o out/win-x64-multi
# copy out/win-x64-multi/.playwright/* over out/win-x64/.playwright/
```

At runtime Woody points Playwright at that folder via
`PLAYWRIGHT_DRIVER_SEARCH_PATH` (only when unset and the folder is
present), so no manual env setup is needed. Apps using Woody that publish
trimmed/AOT must also enable reflection-based JSON serialization
(`JsonSerializerIsReflectionEnabledByDefault=true`) and root
`Microsoft.Playwright` for the trimmer — Playwright's transport still uses
reflection-based JSON internally (1.66); Woody's own CLI/MCP projects
already set both. The same publish steps apply to `src/Woody.Mcp`.

## Verifying releases

Release binaries and the library DLL are Authenticode-signed (public certificate in `certs/woody-signing.pem`):

```
osslsigncode verify -in <Woody.Cli.exe> -CAfile certs/woody-signing.pem
```

See `docs/RELEASING.md` for how release artifacts are built and signed.

## License

MIT — see `LICENSE`.

## Support this project

If Woody is useful to you, consider sponsoring its development:

[![Sponsor on GitHub](https://img.shields.io/badge/Sponsor-GitHub%20Sponsors-ea4aaa)](https://github.com/sponsors/rodrigoramosrs)

Your support helps keep the library, CLI and MCP server maintained and free for everyone.
