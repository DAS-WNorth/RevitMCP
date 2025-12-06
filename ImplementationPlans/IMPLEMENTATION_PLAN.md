# Revit WebSocket Bridge - Implementation Plan

## Overview
Implement a WebSocket server in the Revit plugin that handles JSON-RPC 2.0 requests.

## Technology Stack

### Revit Plugin (Server)
- **WebSocket Library**: `WatsonWebsocket` (lightweight, easy to use)
- **JSON Parsing**: `System.Text.Json` (built into .NET 8.0)
- **Threading**: Run WebSocket server on background thread to avoid blocking Revit UI

### Test Client
- **Project Type**: .NET 8.0 Console Application
- **WebSocket Client**: `System.Net.WebSockets.ClientWebSocket`
- **JSON**: `System.Text.Json`

## Implementation Steps

### Phase 1: Server Implementation

#### 1.1 Add Dependencies
- Add `WatsonWebsocket` NuGet package to RevitMCPTest project
- Version: Latest stable

#### 1.2 Create WebSocket Server Manager
**File**: `RevitMCPTest/WebSocketServer.cs`
- Class to manage WebSocket server lifecycle
- Handle client connections
- Parse JSON-RPC 2.0 messages
- Route commands to handlers
- Send JSON-RPC 2.0 responses

#### 1.3 Create Command Handler
**File**: `RevitMCPTest/CommandHandler.cs`
- Handle `get_status` command
- Get Revit version from application
- Return structured response

#### 1.4 Integrate with App.cs
- Start server in `OnStartup()`
- Stop server in `OnShutdown()`
- Handle port binding errors with TaskDialog

#### 1.5 Add Assembly Version
- Update `AssemblyInfo.cs` with version 1.0.0
- Use this for `plugin_version` in responses

### Phase 2: Test Client Implementation

#### 2.1 Create Test Client Project
- Add new Console Application project: `RevitMCPTest.TestClient`
- Target: .NET 8.0
- Add to solution

#### 2.2 Implement Test Client
**File**: `RevitMCPTest.TestClient/Program.cs`
- Connect to ws://127.0.0.1:27015
- Send `get_status` JSON-RPC request
- Display response
- Handle connection errors

### Phase 3: Testing

#### 3.1 Build Solution
- Build both projects
- Resolve any compilation errors

#### 3.2 Integration Test
1. Start Revit (loads plugin, starts WebSocket server)
2. Run test client
3. Verify `get_status` response
4. Test error cases (invalid JSON, unknown method)

## Implementation Details

### JSON-RPC 2.0 Request Structure
```csharp
class JsonRpcRequest
{
    public string jsonrpc { get; set; } // "2.0"
    public int id { get; set; }
    public string method { get; set; }
    public object params { get; set; }
}
```

### JSON-RPC 2.0 Response Structure
```csharp
class JsonRpcResponse
{
    public string jsonrpc { get; set; } // "2.0"
    public int id { get; set; }
    public object result { get; set; }
    public JsonRpcError error { get; set; }
}

class JsonRpcError
{
    public int code { get; set; }
    public string message { get; set; }
}
```

### get_status Result Structure
```csharp
class StatusResult
{
    public int revit_version { get; set; }
    public string plugin_version { get; set; }
}
```

## Error Handling

### Server Errors
- Port binding failure: Show TaskDialog, log to journal
- JSON parse errors: Return JSON-RPC error -32700
- Unknown method: Return JSON-RPC error -32601
- Internal errors: Return JSON-RPC error -32603

### Client Errors
- Connection failure: Display error message
- Invalid response: Display error message
- Timeout: Display timeout message

## Testing Checklist

- [ ] Server starts successfully on Revit startup
- [ ] Client can connect to ws://127.0.0.1:27015
- [ ] `get_status` returns correct Revit version
- [ ] `get_status` returns correct plugin version (1.0.0)
- [ ] Invalid JSON returns parse error
- [ ] Unknown method returns method not found error
- [ ] Port conflict shows error dialog
- [ ] Server stops cleanly on Revit shutdown

## Future Enhancements (Out of Scope)
- Authentication/authorization
- Multiple simultaneous clients
- Additional Revit commands
- Async notifications
- Full MCP protocol support
