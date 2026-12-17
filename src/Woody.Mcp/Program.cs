using System;
using System.Reflection;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;
using Woody.Mcp;

var builder = Host.CreateApplicationBuilder(args);

// stdout is reserved for the MCP stdio protocol: logs go to stderr.
builder.Logging.AddConsole(options =>
{
    options.LogToStandardErrorThreshold = LogLevel.Debug;
});

var version = Assembly.GetEntryAssembly()?.GetName().Version?.ToString() ?? "1.0.2";

builder.Services
    .AddMcpServer(options =>
    {
        options.ServerInfo = new ModelContextProtocol.Protocol.Implementation
        {
            Name = "Woody",
            Version = version
        };
    })
    .WithStdioServerTransport()
    .WithTools<WoodyTools>();

var host = builder.Build();
host.Services.GetRequiredService<ILogger<Program>>().LogInformation("Woody MCP server starting (stdio)...");
await host.RunAsync();
