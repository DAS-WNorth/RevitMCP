# RevitMCP Project

## Solution Overview

The RevitMCP solution enables AI assistants like Claude to interact with Autodesk Revit through natural language commands. The system uses a two-tier architecture:

1. **RevitBridge** - A Revit plugin that exposes Revit API functionality through a WebSocket server
2. **RevitMCP** - An MCP server that translates between the Model Context Protocol and RevitBridge

This architecture allows Claude Code and other MCP clients to query Revit data, execute code, manipulate models, and capture views - all through conversational commands. For example, you can ask Claude to "create a wall in Revit" or "get all the doors in the current document" and it will execute the appropriate Revit API calls.

**Key Benefits:**
- **Natural Language Interface** - Interact with Revit using plain English instead of writing code
- **Full API Access** - Execute arbitrary C# code with complete Revit API access
- **Element Querying** - Search and filter elements by category, type, and properties
- **Orientation Data** - Get detailed spatial information including wall orientations and family instance facing directions
- **Safe Execution** - Thread-safe operations using Revit's ExternalEvent pattern
- **Extensible** - Easy to add new tools and capabilities

## Component Details

This project consists of two main components that work together to expose Autodesk Revit functionality through the Model Context Protocol (MCP):

### RevitBridge - Revit Plugin with WebSocket Server

**RevitBridge** is a Revit .NET plugin that runs inside Revit and exposes Revit API functionality through a local WebSocket server (port 27015) using JSON-RPC 2.0 protocol.

**Exposed Functionality:**
- **get_status** - Get Revit version and plugin information
- **execute_code** - Execute C# code dynamically with full Revit API access
- **get_elements** - Query elements by category and/or type name with filtering
- **get_selected_elements** - Get information about currently selected elements
- **take_screenshot** - Capture screenshots of Revit views
- **search_api_docs** - Search Revit API documentation by keyword with relevance scoring
- **get_api_doc** - Get detailed documentation for specific API members

The plugin automatically starts the WebSocket server when Revit launches and provides thread-safe execution of Revit API operations using the ExternalEvent pattern.

### RevitMCP - MCP Server

**RevitMCP** is an ASP.NET Core HTTP server (port 3000) that implements the Model Context Protocol, allowing MCP clients like Claude Code to interact with Revit through natural language commands. It acts as a translation layer between MCP and the RevitBridge WebSocket server.

**Architecture:**
```
Claude Code (MCP Client)
    ↕ HTTP (MCP Protocol)
RevitMCP Server (ASP.NET Core, port 3000)
    ↕ WebSocket (JSON-RPC 2.0)
RevitBridge Plugin (Revit .NET, port 27015)
    ↕ Revit API
Revit Application
```

The MCP server automatically discovers and exposes tools through the ModelContextProtocol SDK for .NET, forwards requests to RevitBridge, and returns results to the MCP client.

## Building the Projects

### Build RevitBridge Only

```bash
"C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\msbuild.exe" "C:\Projects\RevitMCPTest\RevitBridge\RevitBridge.csproj" /property:Configuration=R2025 -restore
```

**Important:** When building RevitBridge, there is a prebuild event that will automatically close Revit for you. This ensures that the .dll file is not locked during the build process. After the build completes, the .dll will be compiled and copied into the Revit output directory. You will then need to restart Revit in order for the updated .dll to be reloaded by Revit.

### Build RevitMCP Only

```bash
"C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\msbuild.exe" "C:\Projects\RevitMCPTest\RevitMCP\RevitMCP.csproj" /property:Configuration=Debug -restore
```

After building, restart the RevitMCP server to load the updated code.

### Build Full Solution

```bash
"C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\msbuild.exe" "C:\Projects\RevitMCPTest\RevitMCP.slnx" /property:Configuration=R2025 -restore
```

This builds all projects in the solution including RevitBridge, RevitMCP, and test clients.

## Running the System

1. **Start Revit** - Launch Revit 2025, which will automatically load the RevitBridge plugin (starts silently without popup)
2. **Start RevitMCP Server** - Run the MCP server: `dotnet run` from the RevitMCP directory
3. **Connect MCP Client** - Claude Code will automatically connect via the `.mcp.json` configuration

## Connection Resilience

The system implements automatic reconnection in both directions, making it resilient to component restarts:

### When RevitBridge Restarts (Revit closes/reopens)
- RevitMCP automatically detects the closed connection
- Creates a new WebSocket connection
- Transparently retries the failed request
- **No manual intervention required**

### When RevitMCP Server Restarts
- Connects to running RevitBridge on first request
- Lazy connection establishment (happens automatically)
- **No manual intervention required**

### Automatic Retry Logic
All requests automatically retry once on connection errors:
```
Request → Connection Error → Reconnect → Retry → Success
```

**Benefits:**
- ✅ Restart either component independently without restarting the other
- ✅ No two-attempt requirement - single request succeeds after reconnection
- ✅ Transparent recovery - connection errors handled automatically
- ✅ No user-facing errors during normal reconnection scenarios

**Example:** If you restart Revit while working, simply continue making requests to Claude - the first request will automatically reconnect and succeed.

## Best Practices

### Taking Screenshots

When using the `take_screenshot` tool, **always save screenshots to a file** rather than returning base64 image data. This prevents excessive context usage.

**Recommended approach:**
```python
# Create claudeimages directory if it doesn't exist
# Save screenshot to file
take_screenshot(
    output_path="C:\\Projects\\RevitMCPTest\\claudeimages\\screenshot.png",
    width=1920,
    height=1080
)

# Then read the file to view it
Read(file_path="C:\\Projects\\RevitMCPTest\\claudeimages\\screenshot.png")
```

**Avoid:**
```python
# DON'T return base64 data - uses too much context
take_screenshot(width=1920, height=1080)  # Returns large base64 string
```

This approach keeps context usage efficient while still allowing you to view and analyze screenshots.

## Version Management

### Current Version: 1.2.0

Both RevitBridge and RevitMCP are versioned together and should always be kept in sync:

- **RevitBridge Version**: 1.2.0 (in `App.cs` - assembly version)
- **RevitMCP Version**: 1.2.0 (in SPEC.md)
- **SPEC Files**: Both `SPEC.md` files must reflect the same version

### Versioning Guidelines

**When making changes:**

1. **Update Assembly Version** in `RevitBridge\Properties\AssemblyInfo.cs`:
   ```csharp
   [assembly: AssemblyVersion("1.2.0.0")]
   [assembly: AssemblyFileVersion("1.2.0.0")]
   ```

2. **Update SPEC Files**:
   - `SPEC.md` (RevitBridge): Update version and add changelog entry
   - `RevitMCP\SPEC.md`: Update version, server metadata, and changelog entry

3. **Update CLAUDE.md**: Update the current version number in this section

4. **Changelog Format**:
   - Use semantic versioning (MAJOR.MINOR.PATCH)
   - MAJOR: Breaking changes
   - MINOR: New features (backward compatible)
   - PATCH: Bug fixes
   - Document all changes with bullet points

**Version History:**
- **1.2.0**: Added API documentation search tools (`search_api_docs`, `get_api_doc`)
- **1.1.0**: Added transaction failure handling with auto-rollback
- **1.0.2**: Added screenshot tool with visual style control
- **1.0.1**: Added element query tools
- **1.0.0**: Initial release

**Important:** The plugin_version returned by `get_status` must match the version in the SPEC files. This ensures consistency across the entire system and proper version tracking.

## Project Structure

- **RevitBridge/** - Revit plugin (.NET 8.0) with WebSocket server
- **RevitMCP/** - MCP server (ASP.NET Core, .NET 8.0)
- **RevitBridge.TestClient/** - Test client for WebSocket testing
- **RevitFiles/** - Sample Revit files for testing
- **claudeimages/** - Directory for screenshot outputs (recommended)
- **SPEC.md** - RevitBridge WebSocket protocol specification
- **RevitMCP/SPEC.md** - RevitMCP server specification
