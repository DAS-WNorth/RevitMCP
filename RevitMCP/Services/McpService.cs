using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Nodes;
using RevitMCP.Models;

namespace RevitMCP.Services;

public class McpService
{
    private readonly RevitBridgeClient _revitBridge;
    private readonly ILogger<McpService> _logger;
    private readonly ConcurrentDictionary<string, SseConnection> _connections = new();
    private int _connectionIdCounter = 0;

    public McpService(RevitBridgeClient revitBridge, ILogger<McpService> logger)
    {
        _revitBridge = revitBridge;
        _logger = logger;
    }

    public string CreateConnection()
    {
        var connectionId = Interlocked.Increment(ref _connectionIdCounter).ToString();
        var connection = new SseConnection(connectionId);
        _connections.TryAdd(connectionId, connection);
        _logger.LogInformation("Created SSE connection {ConnectionId}", connectionId);
        return connectionId;
    }

    public SseConnection? GetConnection(string connectionId)
    {
        _connections.TryGetValue(connectionId, out var connection);
        return connection;
    }

    public void RemoveConnection(string connectionId)
    {
        if (_connections.TryRemove(connectionId, out _))
        {
            _logger.LogInformation("Removed SSE connection {ConnectionId}", connectionId);
        }
    }

    public async Task<McpMessage> HandleMessageAsync(McpMessage message, CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Handling MCP message: {Method}", message.Method);

        try
        {
            return message.Method switch
            {
                "initialize" => await HandleInitializeAsync(message, cancellationToken),
                "tools/list" => HandleToolsList(message),
                "tools/call" => await HandleToolsCallAsync(message, cancellationToken),
                _ => CreateErrorResponse(message.Id, -32601, $"Method not found: {message.Method}")
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error handling message {Method}", message.Method);
            return CreateErrorResponse(message.Id, -32603, $"Internal error: {ex.Message}");
        }
    }

    private async Task<McpMessage> HandleInitializeAsync(McpMessage message, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Handling initialize request");

        var result = new InitializeResult
        {
            ProtocolVersion = "2024-11-05",
            Capabilities = new ServerCapabilities
            {
                Tools = new { }
            },
            ServerInfo = new ServerInfo
            {
                Name = "revit-mcp",
                Version = "1.0.0"
            }
        };

        // Try to connect to RevitBridge
        await _revitBridge.ConnectAsync(cancellationToken);

        return new McpMessage
        {
            JsonRpc = "2.0",
            Id = message.Id,
            Result = JsonSerializer.SerializeToNode(result)
        };
    }

    private McpMessage HandleToolsList(McpMessage message)
    {
        _logger.LogInformation("Handling tools/list request");

        var tools = new List<Tool>
        {
            new Tool
            {
                Name = "get_status",
                Description = "Get the status of the Revit connection and application information",
                InputSchema = JsonSerializer.SerializeToElement(new
                {
                    type = "object",
                    properties = new { }
                })
            },
            new Tool
            {
                Name = "execute_code",
                Description = "Execute C# code in the Revit context with access to the Revit API. Available variables: doc (Document), uiapp (UIApplication), app (Application).",
                InputSchema = JsonSerializer.SerializeToElement(new
                {
                    type = "object",
                    properties = new
                    {
                        code = new
                        {
                            type = "string",
                            description = "C# code to execute. You have access to: doc (current Document), uiapp (UIApplication), app (Application). Use 'return' to return a value."
                        },
                        timeout_ms = new
                        {
                            type = "integer",
                            description = "Execution timeout in milliseconds",
                            @default = 10000
                        }
                    },
                    required = new[] { "code" }
                })
            }
        };

        var result = new ListToolsResult
        {
            Tools = tools
        };

        return new McpMessage
        {
            JsonRpc = "2.0",
            Id = message.Id,
            Result = JsonSerializer.SerializeToNode(result)
        };
    }

    private async Task<McpMessage> HandleToolsCallAsync(McpMessage message, CancellationToken cancellationToken)
    {
        if (message.Params == null)
        {
            return CreateErrorResponse(message.Id, -32602, "Missing params");
        }

        var paramsJson = message.Params.ToString();
        var callParams = JsonSerializer.Deserialize<CallToolParams>(paramsJson!);

        if (callParams == null)
        {
            return CreateErrorResponse(message.Id, -32602, "Invalid params");
        }

        _logger.LogInformation("Handling tools/call request: {ToolName}", callParams.Name);

        return callParams.Name switch
        {
            "get_status" => await HandleGetStatusAsync(message, callParams, cancellationToken),
            "execute_code" => await HandleExecuteCodeAsync(message, callParams, cancellationToken),
            _ => CreateErrorResponse(message.Id, -32602, $"Unknown tool: {callParams.Name}")
        };
    }

    private async Task<McpMessage> HandleGetStatusAsync(McpMessage message, CallToolParams callParams, CancellationToken cancellationToken)
    {
        var response = await _revitBridge.SendRequestAsync("get_status", null, 10000, cancellationToken);

        if (response.Error != null)
        {
            var errorContent = new CallToolResult
            {
                Content = new List<ToolContent>
                {
                    new ToolContent
                    {
                        Type = "text",
                        Text = JsonSerializer.Serialize(new
                        {
                            error = response.Error.Message,
                            code = response.Error.Code
                        }, new JsonSerializerOptions { WriteIndented = true })
                    }
                },
                IsError = true
            };

            return new McpMessage
            {
                JsonRpc = "2.0",
                Id = message.Id,
                Result = JsonSerializer.SerializeToNode(errorContent)
            };
        }

        var content = new CallToolResult
        {
            Content = new List<ToolContent>
            {
                new ToolContent
                {
                    Type = "text",
                    Text = JsonSerializer.Serialize(response.Result, new JsonSerializerOptions { WriteIndented = true })
                }
            },
            IsError = false
        };

        return new McpMessage
        {
            JsonRpc = "2.0",
            Id = message.Id,
            Result = JsonSerializer.SerializeToNode(content)
        };
    }

    private async Task<McpMessage> HandleExecuteCodeAsync(McpMessage message, CallToolParams callParams, CancellationToken cancellationToken)
    {
        // Extract and validate parameters
        var argsJson = callParams.Arguments?.ToString();
        if (string.IsNullOrEmpty(argsJson))
        {
            return CreateErrorResponse(message.Id, -32602, "Missing 'code' parameter");
        }

        var args = JsonSerializer.Deserialize<JsonElement>(argsJson);

        if (!args.TryGetProperty("code", out var codeElement))
        {
            return CreateErrorResponse(message.Id, -32602, "Missing required parameter: code");
        }

        string code = codeElement.GetString() ?? "";
        if (string.IsNullOrWhiteSpace(code))
        {
            return CreateErrorResponse(message.Id, -32602, "Code parameter cannot be empty");
        }

        // Get optional timeout (default 10000ms)
        int timeoutMs = 10000;
        if (args.TryGetProperty("timeout_ms", out var timeoutElement))
        {
            timeoutMs = timeoutElement.GetInt32();
        }

        _logger.LogInformation("Executing code with timeout {TimeoutMs}ms", timeoutMs);

        // Build JSON-RPC request parameters
        var parameters = new
        {
            code = code,
            timeout_ms = timeoutMs
        };

        // Send request to RevitBridge (add 5s buffer to timeout)
        var response = await _revitBridge.SendRequestAsync("execute_code", parameters, timeoutMs + 5000, cancellationToken);

        // Handle errors from RevitBridge
        if (response.Error != null)
        {
            _logger.LogWarning("Code execution failed: {Error}", response.Error.Message);

            var errorContent = new CallToolResult
            {
                Content = new List<ToolContent>
                {
                    new ToolContent
                    {
                        Type = "text",
                        Text = $"Error executing code:\n{response.Error.Message}"
                    }
                },
                IsError = true
            };

            return new McpMessage
            {
                JsonRpc = "2.0",
                Id = message.Id,
                Result = JsonSerializer.SerializeToNode(errorContent)
            };
        }

        // Format successful response
        var resultText = JsonSerializer.Serialize(response.Result, new JsonSerializerOptions { WriteIndented = true });
        _logger.LogInformation("Code executed successfully");

        var content = new CallToolResult
        {
            Content = new List<ToolContent>
            {
                new ToolContent
                {
                    Type = "text",
                    Text = resultText
                }
            },
            IsError = false
        };

        return new McpMessage
        {
            JsonRpc = "2.0",
            Id = message.Id,
            Result = JsonSerializer.SerializeToNode(content)
        };
    }

    private McpMessage CreateErrorResponse(object? id, int code, string message)
    {
        return new McpMessage
        {
            JsonRpc = "2.0",
            Id = id,
            Error = new McpError
            {
                Code = code,
                Message = message
            }
        };
    }
}

public class SseConnection
{
    public string Id { get; }
    public ConcurrentQueue<string> MessageQueue { get; } = new();
    public SemaphoreSlim MessageAvailable { get; } = new(0);

    public SseConnection(string id)
    {
        Id = id;
    }

    public void QueueMessage(string message)
    {
        MessageQueue.Enqueue(message);
        MessageAvailable.Release();
    }
}
