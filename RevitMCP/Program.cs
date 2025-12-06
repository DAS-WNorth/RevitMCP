using ModelContextProtocol.AspNetCore;
using RevitMCP.Services;

var builder = WebApplication.CreateBuilder(args);

// Configure logging
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.SetMinimumLevel(LogLevel.Information);

// Add RevitBridge client as singleton
builder.Services.AddSingleton<RevitBridgeClient>();

// Add MCP server with HTTP transport
builder.Services.AddMcpServer()
    .WithHttpTransport()
    .WithToolsFromAssembly();  // Auto-discover tools with [McpServerToolType] and [McpServerTool] attributes

var app = builder.Build();

var logger = app.Services.GetRequiredService<ILogger<Program>>();

// Map MCP endpoint
app.MapMcp();

logger.LogInformation("RevitMCP server starting on http://localhost:3000");

app.Run("http://localhost:3000");
