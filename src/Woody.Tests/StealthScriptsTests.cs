using Microsoft.Extensions.Options;
using Woody.Configuration;
using Woody.Stealth;
using Xunit;

namespace Woody.Tests;

public class StealthScriptsTests
{
    private static BrowserStealthOptions CreateConfiguredOptions() => new()
    {
        Enabled = true,
        Browser = "msedge",
        Locale = "pt-BR",
        TimeZoneId = "America/Sao_Paulo",
        Viewport = new StealthViewport(1920, 1080),
        MinActionDelayMs = 200,
        MaxActionDelayMs = 1200,
        SimulateKeystrokes = true,
        HumanizedScroll = true,
        ExtraChromiumArgs = new()
        {
            "--disable-blink-features=AutomationControlled",
            "--window-size=1920,1080"
        }
    };

    [Fact]
    public void Options_Should_Have_Stealth_Enabled()
    {
        Assert.True(CreateConfiguredOptions().Enabled);
    }

    [Fact]
    public void Options_Should_Have_PtBr_Locale()
    {
        var options = CreateConfiguredOptions();
        Assert.Equal("pt-BR", options.Locale);
        Assert.Equal("America/Sao_Paulo", options.TimeZoneId);
    }

    [Fact]
    public void Viewport_Should_Be_1920x1080()
    {
        var options = CreateConfiguredOptions();
        Assert.Equal(1920, options.Viewport!.Width);
        Assert.Equal(1080, options.Viewport.Height);
    }

    [Fact]
    public void ExtraChromiumArgs_Should_Disable_AutomationControlled()
    {
        var options = CreateConfiguredOptions();
        Assert.Contains("--disable-blink-features=AutomationControlled", options.ExtraChromiumArgs);
        Assert.Contains("--window-size=1920,1080", options.ExtraChromiumArgs);
    }

    [Fact]
    public void CreateDefault_Should_Be_Stealth_Enabled_And_Headless()
    {
        var options = BrowserStealthOptions.CreateDefault();
        Assert.True(options.Enabled);
        Assert.True(options.Headless);
        Assert.Contains("--disable-blink-features=AutomationControlled", options.ExtraChromiumArgs);
        Assert.Contains("--window-size=1920,1080", options.ExtraChromiumArgs);
    }

    [Fact]
    public void CreateDefault_Should_Enable_Humanized_Actions()
    {
        var options = BrowserStealthOptions.CreateDefault();
        Assert.True(options.SimulateKeystrokes);
        Assert.True(options.HumanizedScroll);
        Assert.Equal(200, options.MinActionDelayMs);
        Assert.Equal(1200, options.MaxActionDelayMs);
    }

    [Fact]
    public void InitScript_Should_Not_Be_Empty()
    {
        Assert.NotEmpty(StealthScripts.InitScript);
        Assert.Contains("navigator.webdriver", StealthScripts.InitScript);
        Assert.Contains("window.chrome", StealthScripts.InitScript);
        Assert.Contains("navigator.languages", StealthScripts.InitScript);
        Assert.Contains("deviceMemory", StealthScripts.InitScript);
        Assert.Contains("hardwareConcurrency", StealthScripts.InitScript);
        Assert.Contains("webgl", StealthScripts.InitScript);
    }

    [Fact]
    public void InitScript_Should_Define_Chrome_Runtime()
    {
        Assert.Contains("chrome.runtime", StealthScripts.InitScript);
        Assert.Contains("chrome.app", StealthScripts.InitScript);
        Assert.Contains("chrome.loadTimes", StealthScripts.InitScript);
        Assert.Contains("chrome.csi", StealthScripts.InitScript);
    }

    [Fact]
    public void InitScript_Should_Set_Languages_To_PtBr()
    {
        Assert.Contains("pt-BR", StealthScripts.InitScript);
        Assert.Contains("'pt'", StealthScripts.InitScript);
        Assert.Contains("'en-US'", StealthScripts.InitScript);
    }

    [Fact]
    public void InitScript_Should_Spoof_WebGL_Vendor()
    {
        Assert.Contains("Intel Inc.", StealthScripts.InitScript);
        Assert.Contains("Intel Iris Xe Graphics", StealthScripts.InitScript);
    }

    [Fact]
    public void InitScript_Should_Hide_Playwright_And_Cdc_Leaks()
    {
        Assert.Contains("__pwInitScripts", StealthScripts.InitScript);
        Assert.Contains("cdc_", StealthScripts.InitScript);
    }

    [Fact]
    public void OptionsMonitor_Should_Bind_From_Config()
    {
        var options = Options.Create(new BrowserStealthOptions
        {
            Enabled = false,
            Locale = "en-US",
            Viewport = new StealthViewport(1280, 720),
            SimulateKeystrokes = false
        });

        Assert.False(options.Value.Enabled);
        Assert.Equal("en-US", options.Value.Locale);
        Assert.Equal(1280, options.Value.Viewport!.Width);
        Assert.Equal(720, options.Value.Viewport.Height);
        Assert.False(options.Value.SimulateKeystrokes);
    }
}
