# Woody

[![NuGet](https://img.shields.io/nuget/v/Woody)](https://www.nuget.org/packages/Woody) [![GitHub release](https://img.shields.io/github/v/release/rodrigoramosrs/woody)](https://github.com/rodrigoramosrs/woody/releases/latest) [![CI](https://img.shields.io/github/actions/workflow/status/rodrigoramosrs/woody/ci.yml)](https://github.com/rodrigoramosrs/woody/actions/workflows/ci.yml) ![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4) ![Platforms](https://img.shields.io/badge/platforms-Windows%20%7C%20Linux%20%7C%20macOS-informational) ![Signed](https://img.shields.io/badge/binaries-Authenticode%20signed-brightgreen)

**Português (Brasil)** · [English](README.md)

Browser Playwright com stealth para .NET - front end de browser standalone com modo stealth avançado, extraído de um agente de testes de penetração. O Woody esconde fingerprints de automação (navigator.webdriver, vazamentos de CDP/Playwright, variáveis cdc_*), falsifica propriedades de navigator/WebGL de forma consistente, rotaciona fingerprints de navegador coerentes por host e oferece ações humanizadas (movimento de mouse em Bézier, digitação caractere a caractere, scroll por etapas).

Disponível como **biblioteca** (`Woody`), **CLI standalone** (`Woody.Cli`) e **servidor MCP** (`Woody.Mcp`, stdio).

## Estrutura

| Projeto | Responsabilidade |
|---|---|
| `src/Woody` (biblioteca) | `Stealth/StealthScripts` (script de inicialização), `HumanizedActions`, `Configuration/BrowserStealthOptions`, `Fingerprint/FingerprintRotator`, núcleo de sessão `StealthBrowser` (launch/contexto/fetch/check/screenshot) |
| `src/Woody.Cli` | Front end de linha de comando standalone sobre a biblioteca (`fetch`, `check`, `screenshot`, `stealth-script`) |
| `src/Woody.Mcp` | Servidor MCP stdio expondo o mesmo núcleo como ferramentas (`woody_fetch`, `woody_check`, `woody_screenshot`, `woody_stealth_script`) |
| `src/Woody.Tests` | Testes unitários (conteúdo do script stealth, opções, consistência de fingerprint) |

## Uso da biblioteca

```csharp
using Woody;
using Woody.Configuration;

// Fetch único com defaults stealth (headless):
await using var browser = await StealthBrowser.LaunchAsync();
var page = await browser.FetchAsync("https://example.com");
Console.WriteLine(page.Title);

// Auditoria de vazamentos de automação:
var check = await browser.CheckAsync("https://example.com");
Console.WriteLine(check.WebDriver); // false/ausente quando o stealth está ativo

// Uso avançado: suas próprias opções de launch vindas de configuração.
var options = BrowserStealthOptions.CreateDefault();
options.Browser = "msedge";
options.ExecutablePath = @"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"; // Edge real: coerência genuína de UA/TLS
await using var session = await StealthBrowser.LaunchAsync(options);
var p = await session.NewPageAsync("example.com");
await p.GotoAsync("https://example.com");
await p.ClickHumanizedAsync(p.GetByText("More information"));
```

Quando um caminho de executável explícito (Edge/Chrome real) está definido e nenhum user agent é configurado, o Woody mantém o UA genuíno do navegador para UA, fingerprint TLS e client hints permanecerem coerentes.

Aplicações hospedeiras também podem consumir só os blocos básicos: injetar `StealthScripts.InitScript` via `AddInitScriptAsync`, usar as extensões `HumanizedActions` e/ou conduzir o `FingerprintRotator` por host.

## Uso da CLI

```bash
dotnet run --project src/Woody.Cli -- fetch https://example.com
dotnet run --project src/Woody.Cli -- check https://example.com --json
dotnet run --project src/Woody.Cli -- screenshot https://example.com -o example.png --full-page
dotnet run --project src/Woody.Cli -- stealth-script
```

Opções: `--json`, `--headed`, `--no-stealth`, `--browser <chromium|chrome|msedge|firefox|webkit>`, `--executable-path <caminho>`, `--user-agent`, `--locale`, `--timezone`, `--proxy`, `--proxy-username`, `--proxy-password`, `--user-data-dir`, `--wait-ms`, `--timeout-ms`, `--full-page`, `-o/--output`. Rode com `--help` para detalhes. Os browsers do Playwright são necessários (`pwsh bin/Debug/net10.0/playwright.ps1 install chromium`) ou use um Edge/Chrome real via `--executable-path`.

## Uso do servidor MCP

Builde e rode o servidor stdio, depois aponte qualquer cliente MCP para ele:

```bash
dotnet run --project src/Woody.Mcp
```

Ferramentas: `woody_fetch` (URL → URL final/status/título/texto do corpo em JSON), `woody_check` (sinais de vazamento de automação em JSON), `woody_screenshot` (URL + caminho de saída → PNG salvo), `woody_stealth_script` (o texto do script de inicialização).

Exemplo de configuração de cliente MCP:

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

Instale o pacote da biblioteca:

```bash
dotnet add package Woody
```

Requer um binário de browser do Playwright em runtime (`pwsh playwright.ps1 install`) ou um Edge/Chrome real via `ExecutablePath`/`--executable-path`. Status da publicação e passo a passo: [docs/nuget-publishing.pt-BR.md](docs/nuget-publishing.pt-BR.md).

## Build e testes

```bash
dotnet build Woody.slnx
dotnet test Woody.slnx
```

## Publicação para qualquer plataforma (trimmed / NativeAOT)

O Woody roda em Windows, Linux e macOS. Publique no sistema operacional
destino (ou via CI por RID) — o NativeAOT não faz cross-compile entre SOs:

```
dotnet publish src/Woody.Cli -c Release -r win-x64 --self-contained -p:PublishTrimmed=true -p:PublishSingleFile=true -o out/win-x64
dotnet publish src/Woody.Cli -c Release -r linux-x64 --self-contained -p:PublishTrimmed=true -p:PublishSingleFile=true -o out/linux-x64
```

No publish single-file, o binário node do driver do Playwright vai
embutido no exe em vez de solto; por isso coloque a pasta `.playwright`
completa de um publish multi-file normal do mesmo RID ao lado do exe:

```
dotnet publish src/Woody.Cli -c Release -r win-x64 --self-contained -o out/win-x64-multi
# copie out/win-x64-multi/.playwright/* sobre out/win-x64/.playwright/
```

Em runtime o Woody aponta o Playwright para essa pasta via
`PLAYWRIGHT_DRIVER_SEARCH_PATH` (apenas quando não definida e a pasta
está presente) — nenhum ajuste manual de ambiente é necessário. Apps que
usam o Woody com publish trimmed/AOT também precisam ativar a
serialização JSON por reflexão (`JsonSerializerIsReflectionEnabledByDefault=true`)
e enraizar `Microsoft.Playwright` no trimmer — o transporte do Playwright
ainda usa serialização JSON por reflexão internamente (1.66); os projetos
CLI/MCP do Woody já configuram os dois. Os mesmos passos valem para
`src/Woody.Mcp`.

## Verificando releases

Binários de release e a DLL da biblioteca são assinados com Authenticode (certificado público em `certs/woody-signing.pem`):

```
osslsigncode verify -in <Woody.Cli.exe> -CAfile certs/woody-signing.pem
```

Veja `docs/RELEASING.md` para como os artefatos de release são gerados e assinados.

## Licença

MIT - veja `LICENSE`.

## Apoie este projeto

Se o Woody é útil para você, considere patrocinar o desenvolvimento:

[![Patrocinar](https://img.shields.io/badge/Patrocinar-GitHub%20Sponsors-ea4aaa)](https://github.com/sponsors/rodrigoramosrs)

Seu apoio ajuda a manter a biblioteca, a CLI e o servidor MCP em evolução e gratuitos para todo mundo.
