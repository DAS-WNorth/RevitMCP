# RevitMCP Server Specification

## Overview
RevitMCP is a Model Context Protocol (MCP) server that provides MCP clients (like Claude Desktop, Claude Code, etc.) with tools to interact with Autodesk Revit. It acts as a bridge between the MCP protocol and the RevitBridge WebSocket server.

**Implementation**: Built using the official [ModelContextProtocol SDK for .NET](https://github.com/modelcontextprotocol/csharp-sdk)

## Architecture

```
MCP Client (Claude Desktop/Code)
    ↕ HTTP (MCP Protocol)
RevitMCP Server (ASP.NET Core on port 3000)
    ↕ WebSocket (JSON-RPC 2.0)
RevitBridge Plugin
    ↕ Revit API
Revit Application
```

## Server Configuration

### Transport
- **Protocol**: MCP over HTTP (Streamable HTTP)
- **HTTP Server**: ASP.NET Core on http://localhost:3000
- **Endpoints**: Automatically configured by ModelContextProtocol.AspNetCore SDK via `MapMcp()`
- **Platform**: .NET 8.0
- **Execution**: Standalone web server
- **Lifecycle**: Started manually, remains running until stopped

### WebSocket Client Configuration
- **Target**: ws://127.0.0.1:27015/ (RevitBridge server)
- **Protocol**: JSON-RPC 2.0
- **Reconnection**: Automatic reconnection with exponential backoff
- **Timeout**: 30 seconds for Revit operations

## MCP Server Information

### Server Metadata
```json
{
  "name": "revit-mcp",
  "version": "1.2.0",
  "capabilities": {
    "tools": {}
  }
}
```

## MCP Tools

### 1. get_status
Get the status of the Revit connection and application information.

**Method Name**: `GetStatusAsync`

**Input Schema:**
```json
{}
```

**Output:**
```json
{
  "revit_version": 2025,
  "plugin_version": "1.0.0.0"
}
```

**Errors:**
- Connection error if RevitBridge is not running
- WebSocket timeout errors

---

### 2. execute_code
Execute C# code in the Revit context with access to the Revit API.

**Method Name**: `ExecuteCodeAsync`

**Input Schema:**
```json
{
  "code": "string (required) - C# code to execute",
  "timeout_ms": "integer (optional) - Execution timeout in milliseconds, default 10000"
}
```

**Output:**
```json
{
  "success": true,
  "output": "string - Console output from execution",
  "return_value": "string - Value returned by the code",
  "execution_time_ms": 156
}
```

**Errors:**
- Compilation error with details
- Runtime error with stack trace
- Timeout error

**Available Variables:**
- `doc` - Current Revit Document
- `uiapp` - UIApplication instance
- `app` - Application instance

**Example:**
```csharp
// Get all walls in the active document
var walls = new FilteredElementCollector(doc)
    .OfClass(typeof(Wall))
    .ToList();
return $"Found {walls.Count} walls";
```

---

### 3. get_elements
Query Revit elements by category and/or type name.

**Method Name**: `GetElementsAsync`

**Input Schema:**
```json
{
  "category": "string (optional) - Filter by Revit category name (e.g., 'Walls', 'Doors', 'Windows')",
  "type_name": "string (optional) - Filter by type or family name with wildcard support (* for any characters, ? for single character)"
}
```

**Output:**
```json
{
  "count": 2,
  "elements": [
    {
      "id": 314332,
      "name": "Wall-Ext_215Bwk",
      "category": "Walls",
      "type_name": "Wall-Ext_215Bwk",
      "family_name": "Basic Wall",
      "type_id": 45410,
      "location": {
        "type": "curve",
        "point": null,
        "start": {"x": 0, "y": 0, "z": 0},
        "end": {"x": 30, "y": 0, "z": 0}
      },
      "bounding_box": {
        "min": {"x": -0.35, "y": -0.35, "z": 0},
        "max": {"x": 30.35, "y": 0.35, "z": 10}
      },
      "orientation": {"x": 0, "y": 1, "z": 0},
      "facing_orientation": null,
      "hand_orientation": null
    }
  ]
}
```

**Element Properties:**
- `id` - Element ID
- `name` - Element name
- `category` - Category name
- `type_name` - Element type name
- `family_name` - Family name (if applicable)
- `type_id` - Element type ID
- `location` - Location information (point, curve, or none)
- `bounding_box` - Min/max coordinates
- `orientation` - Orientation vector for Walls (XYZ)
- `facing_orientation` - Facing direction for FamilyInstances (doors, windows)
- `hand_orientation` - Hand orientation for FamilyInstances

**Errors:**
- `-32004`: No active document open in Revit
- `-32602`: Invalid parameters
- `-32603`: Internal error during query

**Example:**
```typescript
// Get all walls
await mcp__revit__get_elements({ category: "Walls" })

// Get doors with pattern
await mcp__revit__get_elements({ category: "Doors", type_name: "Single*" })
```

---

### 4. get_selected_elements
Get information about currently selected elements in Revit.

**Method Name**: `GetSelectedElementsAsync`

**Input Schema:**
```json
{}
```

**Output:**
Same format as `get_elements` - returns array of element objects with all properties including orientation data.

**Errors:**
- `-32004`: No active document open in Revit
- `-32603`: Internal error during query

**Example:**
```typescript
// Get selected elements (select elements in Revit first)
await mcp__revit__get_selected_elements()
```

---

### 5. take_screenshot
Capture a screenshot of a Revit view with optional camera control and visual styling.

**Method Name**: `TakeScreenshotAsync`

**Input Schema:**
```json
{
  "view_name": "string (optional) - Name of specific view to capture. If omitted, captures active view",
  "width": "integer (optional) - Width in pixels. If omitted, uses current viewport size",
  "height": "integer (optional) - Height in pixels. If omitted, uses current viewport size",
  "format": "string (optional) - Image format: 'png', 'jpg', or 'bmp'. Default: 'png'",
  "visual_style": "string (optional) - Visual style: 'wireframe', 'hidden_line', 'shaded', 'consistent_colors', 'realistic', 'ray_trace'",
  "view_control": "object (optional) - Camera position and orientation for custom views",
  "output_path": "string (optional) - Absolute file path to save screenshot. If omitted, returns base64-encoded image data"
}
```

**View Control Object (optional):**
```json
{
  "eye_position": {
    "x": 50.0,
    "y": 50.0,
    "z": 20.0
  },
  "target_position": {
    "x": 0.0,
    "y": 0.0,
    "z": 0.0
  },
  "up_direction": {
    "x": 0.0,
    "y": 0.0,
    "z": 1.0
  }
}
```

- `eye_position` (required) - Camera location in feet
- `target_position` (required) - Look-at target in feet
- `up_direction` (optional) - Up vector, defaults to Z-up (0, 0, 1)

**Output (when output_path is specified):**
```json
{
  "success": true,
  "file_path": "C:\\screenshots\\model_view.png",
  "width": 1920,
  "height": 1080,
  "format": "png",
  "visual_style_applied": true
}
```

**Output (when output_path is NOT specified):**
```json
{
  "success": true,
  "image_data": "/9j/4AAQSkZJRgABAQEASABIAAD...",
  "width": 800,
  "height": 600,
  "format": "png",
  "visual_style_applied": true
}
```

**Visual Styles:**
- `wireframe` - Wireframe display
- `hidden_line` - Hidden line display
- `shaded` - Shaded display
- `consistent_colors` - Consistent colors display
- `realistic` - Realistic display
- `ray_trace` - Ray traced display (if available)

**Notes:**
- When `view_control` is specified, a temporary 3D view is created with the camera settings, screenshot is taken, then the view is deleted. This guarantees visual style can be applied.
- When using an existing view (via `view_name` or active view), visual style changes may fail if locked by view template
- The `visual_style_applied` field indicates whether the requested style was successfully applied
- Base64 image data can be large for high-resolution screenshots - consider using `output_path` instead
- Coordinates in `view_control` are in Revit's internal units (feet)
- Screenshot operations have a 60-second timeout

**Errors:**
- `-32004`: No active document open in Revit
- `-32005`: Specified view not found
- `-32006`: Invalid image format
- `-32007`: Failed to write screenshot file
- `-32602`: Invalid parameters

**Example (save to file):**
```typescript
await mcp__revit__take_screenshot({
  width: 1920,
  height: 1080,
  format: "png",
  visual_style: "realistic",
  output_path: "C:\\screenshots\\apartment.png"
})
```

**Example (return base64):**
```typescript
await mcp__revit__take_screenshot({
  width: 800,
  height: 600,
  format: "jpg"
})
```

**Example (with custom camera):**
```typescript
await mcp__revit__take_screenshot({
  width: 1920,
  height: 1080,
  format: "png",
  visual_style: "realistic",
  view_control: {
    eye_position: { x: 50, y: 50, z: 20 },
    target_position: { x: 0, y: 0, z: 0 },
    up_direction: { x: 0, y: 0, z: 1 }
  },
  output_path: "C:\\screenshots\\custom_view.png"
})
```

---

### 6. search_api_docs
Search the Revit API documentation by keyword with filtering and relevance scoring.

**Method Name**: `SearchApiDocsAsync`

**Description**: Search the Revit API documentation to discover available types, methods, properties, and other API members. Returns matching results with relevance scoring based on keyword matches in member names, summaries, parameters, and other documentation fields. Use this to explore the Revit API, find methods to accomplish tasks, or understand API structure.

**Input Schema:**
```json
{
  "keyword": "string (required) - Search term or phrase to find in API documentation",
  "member_types": "array of strings (optional) - Filter by member types: ['Method', 'Property', 'Type', 'Field', 'Enum']",
  "limit": "integer (optional) - Maximum results to return (default: 50, max: 500)",
  "case_sensitive": "boolean (optional) - Whether search is case-sensitive (default: false)"
}
```

**Output:**
```json
{
  "results": [
    {
      "member_name": "Autodesk.Revit.DB.Wall.Create(Autodesk.Revit.DB.Document,...)",
      "member_type": "Method",
      "simple_name": "Create",
      "declaring_type": "Autodesk.Revit.DB.Wall",
      "summary": "Creates a new wall instance in the document...",
      "parameters": [
        {
          "name": "document",
          "description": "The document in which to create the wall"
        },
        {
          "name": "curve",
          "description": "The curve defining the wall location"
        }
      ],
      "returns": "The newly created Wall element",
      "remarks": "This method requires an active transaction...",
      "signature": "public static Wall Create(Document document, Curve curve, ...)"
    }
  ],
  "total_matches": 2713,
  "returned_count": 50,
  "truncated": true
}
```

**Result Properties:**
- `results` - Array of matching API documentation entries
- `total_matches` - Total number of matches found before limiting
- `returned_count` - Actual number of results returned
- `truncated` - Whether results were limited

**Entry Properties:**
- `member_name` - Fully qualified member name
- `member_type` - Type of member (Method, Property, Type, Field, Enum)
- `simple_name` - Short name without namespace
- `declaring_type` - Type that declares this member
- `summary` - Summary description from XML docs
- `parameters` - Array of parameter documentation (for methods)
- `returns` - Return value description
- `remarks` - Additional remarks and notes
- `signature` - Full method/property signature
- `examples` - Code examples (if available)
- `exceptions` - Exception documentation (if available)

**Relevance Scoring:**
Results are ranked by relevance score calculated from:
- Member name match: 100 points
- Simple name match: 80 points
- Summary match: 50 points
- Parameter name match: 30 points
- Parameter description match: 20 points
- Returns description match: 20 points
- Remarks match: 10 points

**Performance Notes:**
- First search loads RevitAPI.xml (~2-3 seconds, ~50,000 entries)
- Subsequent searches use in-memory cache (< 100ms)
- Cache persists for Revit session lifetime

**Errors:**
- `-32602`: Invalid parameters (empty keyword, invalid member_types, limit out of range)
- `-32603`: RevitAPI.xml not found or internal error

**Example (basic search):**
```typescript
await search_api_docs({
  keyword: "wall create"
})
// Returns methods related to creating walls, ranked by relevance
```

**Example (filtered search):**
```typescript
await search_api_docs({
  keyword: "transaction",
  member_types: ["Type", "Method"],
  limit: 10
})
// Returns top 10 transaction-related types and methods
```

**Example (case-sensitive):**
```typescript
await search_api_docs({
  keyword: "Document",
  case_sensitive: true
})
// Returns only exact case matches for "Document"
```

---

### 7. get_api_doc
Get detailed documentation for a specific Revit API member by name.

**Method Name**: `GetApiDocAsync`

**Description**: Retrieve comprehensive documentation for a specific Revit API member using its fully qualified name or by fuzzy matching partial names. Returns detailed information including summary, parameters, return type, exceptions, remarks, and code examples. Use this when you know the specific API member you want to learn about.

**Input Schema:**
```json
{
  "member_name": "string (required) - Fully qualified member name (e.g., 'Autodesk.Revit.DB.Wall.Create')",
  "fuzzy_match": "boolean (optional) - Enable fuzzy matching for partial names (default: false)"
}
```

**Output (exact match or single fuzzy match):**
```json
{
  "member_name": "Autodesk.Revit.DB.Wall",
  "member_type": "Type",
  "simple_name": "Wall",
  "declaring_type": "Autodesk.Revit.DB",
  "summary": "Represents a wall in Autodesk Revit. Walls are vertical planar elements...",
  "parameters": null,
  "returns": null,
  "remarks": "Walls can be created using the Wall.Create methods...",
  "signature": "public class Wall : HostObject",
  "examples": [
    "// Create a simple wall\nWall wall = Wall.Create(doc, curve, levelId, false);"
  ],
  "exceptions": null
}
```

**Output (multiple fuzzy matches):**
```json
[
  {
    "member_name": "Autodesk.Revit.DB.Wall.Create(...)",
    "member_type": "Method",
    ...
  },
  {
    "member_name": "Autodesk.Revit.DB.FaceWall.Create(...)",
    "member_type": "Method",
    ...
  }
]
```

**Output (no match):**
```json
null
```

**Matching Behavior:**
- **fuzzy_match=false** (default): Exact match on fully qualified name or simple name (case-insensitive)
- **fuzzy_match=true**: Partial substring match in member names
  - Single match: Returns single documentation entry object
  - Multiple matches: Returns array of documentation entry objects
  - No matches: Returns `null`

**Errors:**
- `-32602`: Invalid parameters (empty member_name)
- `-32603`: RevitAPI.xml not found or internal error

**Example (exact match):**
```typescript
await get_api_doc({
  member_name: "Autodesk.Revit.DB.Wall"
})
// Returns documentation for the Wall class
```

**Example (fuzzy match - single result):**
```typescript
await get_api_doc({
  member_name: "Wall",
  fuzzy_match: false
})
// Returns Wall class documentation (simple name match)
```

**Example (fuzzy match - multiple results):**
```typescript
await get_api_doc({
  member_name: "Wall.Create",
  fuzzy_match: true
})
// Returns array of all Wall.Create method overloads
```

**Example (no match):**
```typescript
await get_api_doc({
  member_name: "NonExistentClass123"
})
// Returns null
```

**Use Cases:**
1. **Exact lookup**: Get documentation for a known API member
2. **Discover overloads**: Use fuzzy match to find all method overloads
3. **Find related members**: Search for members containing a specific term
4. **Learn API usage**: Read summaries, parameters, and examples

---

## Error Handling

### Connection Errors
When RevitBridge is not available:
```
Error executing code:
The remote party closed the WebSocket connection without completing the close handshake
```

### Timeout Errors
When operations exceed timeout:
```
Error executing code:
Operation timed out after 30000ms
```

### Revit Errors
When Revit operations fail:
```
Error executing code:
[Compilation/Runtime error details from Revit]
```

## Implementation Details

### SDK-Based Architecture

The server uses the official ModelContextProtocol SDK which provides:
- Automatic protocol compliance
- Built-in HTTP transport
- Tool discovery via attributes
- Request/response serialization
- Error handling

### Tool Definition

Tools are defined using C# attributes:

```csharp
[McpServerToolType]
public class RevitTools
{
    [McpServerTool]
    [Description("Tool description")]
    public async Task<object> ToolNameAsync(
        [Description("Parameter description")]
        string parameterName,
        CancellationToken cancellationToken = default)
    {
        // Tool implementation
    }
}
```

### Request/Response Flow

1. MCP client sends HTTP request to server
2. SDK deserializes MCP protocol message
3. SDK invokes appropriate tool method with parameters
4. Tool method calls RevitBridge via WebSocket (JSON-RPC 2.0)
5. RevitBridge executes in Revit context and returns result
6. Tool method returns result to SDK
7. SDK serializes response and sends back to client

### Connection Management

#### RevitBridge WebSocket Connection
- **Client Instance**: Singleton `RevitBridgeClient` manages WebSocket connection to RevitBridge
- **Connection Lifecycle**: Lazy connection established on first tool invocation
- **Session Persistence**: WebSocket connection maintained throughout server session

#### Automatic Reconnection
The RevitMCP server implements robust automatic reconnection with the following behavior:

**When RevitBridge Restarts** (e.g., Revit closes and reopens):
1. Server detects closed WebSocket connection
2. Disposes old WebSocket instance and creates new one
3. Reconnects automatically on next tool invocation
4. Transparently retries the failed request

**When RevitMCP Restarts**:
1. New `RevitBridgeClient` singleton instance created
2. Connects to running RevitBridge on first tool invocation
3. No intervention required if RevitBridge is already running

**Automatic Retry Logic**:
- All tool requests automatically retry once on connection errors
- **Flow**: Request → Connection Error → Reconnect → Retry → Return Result
- Errors are only surfaced to MCP clients if retry also fails
- This makes reconnection transparent to end users

**Example Behavior**:
```
User Request → Tool Call → WebSocket Closed Error
           → Create New WebSocket → Reconnect to RevitBridge
           → Retry Tool Call → Success → Return to User
```

**Benefits**:
- ✅ No manual intervention required when Revit restarts
- ✅ No manual intervention required when RevitMCP server restarts
- ✅ Single request succeeds even if connection was closed
- ✅ Transparent recovery without user-facing errors

**Implementation Details**:
- Closed WebSocket instances are properly disposed
- New WebSocket created for each reconnection
- Retry logic handles all connection-related exceptions
- Maximum 2 attempts per request (initial + 1 retry)

### Logging

- Standard ASP.NET Core logging infrastructure
- Log levels: Information, Warning, Error
- Logs tool invocations, WebSocket operations, and errors
- Console output for development

## Dependencies

- **.NET 8.0**: Runtime platform
- **ModelContextProtocol (0.4.1-preview.1)**: Core MCP SDK
- **ModelContextProtocol.AspNetCore (0.4.1-preview.1)**: ASP.NET Core integration
- **System.Net.WebSockets.Client**: WebSocket client for RevitBridge communication

## Configuration

### MCP Client Configuration (.mcp.json)

**For Claude Code:**
```json
{
  "mcpServers": {
    "revit": {
      "url": "http://localhost:3000"
    }
  }
}
```

Place this file in your project root (`.mcp.json`) or user config directory (`~/.claude/.mcp.json`)

### Environment Variables

The following environment variables can be used to configure the server:

- `ASPNETCORE_URLS` - Override default port (default: http://localhost:3000)
- `ASPNETCORE_ENVIRONMENT` - Set environment (Development, Production)
- `Logging__LogLevel__Default` - Set logging level (Information, Debug, etc.)

## Usage Example

### Starting the Server

```bash
cd C:\Projects\RevitMCPTest\RevitMCP
dotnet run
```

Server will start on `http://localhost:3000`

### Example Conversation

**User**: "What's the status of Revit?"

**Claude Code**: *Calls `get_status` tool via MCP*

**Response**:
```json
{
  "revit_version": 2025,
  "plugin_version": "1.0.0.0"
}
```

---

**User**: "Create a wall in Revit from (0,0,0) to (10,0,0)"

**Claude Code**: *Calls `execute_code` tool with wall creation code*

**Response**:
```json
{
  "success": true,
  "output": "",
  "return_value": "Created wall with ID: 314317",
  "execution_time_ms": 674
}
```

## Development

### Project Structure

```
RevitMCP/
├── Program.cs                      # Server configuration and startup
├── Tools/
│   └── RevitTools.cs              # MCP tool definitions
├── Services/
│   └── RevitBridgeClient.cs       # WebSocket client for RevitBridge
└── Models/
    └── JsonRpc.cs                 # JSON-RPC models for RevitBridge communication
```

### Adding New Tools

1. Add method to `RevitTools` class
2. Decorate with `[McpServerTool]` attribute
3. Add `[Description]` attributes for documentation
4. Implement tool logic
5. SDK automatically discovers and registers the tool

Example:
```csharp
[McpServerTool]
[Description("Get all walls in the current document")]
public async Task<object> GetWallsAsync(CancellationToken cancellationToken = default)
{
    var response = await _revitBridge.SendRequestAsync("get_elements",
        new { category = "Walls" },
        10000,
        cancellationToken);

    return response.Result ?? new { error = "No result" };
}
```

## Testing

### Manual Testing

**Test get_status:**
```bash
# Via RevitBridge.TestClient
cd C:\Projects\RevitMCPTest\RevitBridge.TestClient
dotnet run -- get_status
```

**Test execute_code:**
```bash
# Via RevitBridge.TestClient
dotnet run -- create_wall
```

**Test via MCP (requires Claude Code):**
- Ensure Revit is running with RevitBridge loaded
- Start RevitMCP server
- Reload Claude Code
- Use natural language: "What's the status of Revit?"

## Future Enhancements

### Additional Tools
- `create_element` - Create new Revit elements
- `modify_element` - Update existing elements
- `delete_element` - Remove elements
- `get_parameters` - Read element parameters
- `set_parameters` - Modify element parameters

### Server Improvements
- Caching of frequently accessed data
- Batch operations support
- Progress notifications for long-running operations
- Support for multiple Revit instances
- Transaction management tools
- Comprehensive error codes and messages
- Health check endpoint
- Metrics and monitoring

### Transport Options
- Add stdio transport for command-line launched servers
- WebSocket transport for advanced scenarios

## Version
Specification Version: 1.2.0

## Changelog

### Version 1.2.0
- Added `search_api_docs` tool for searching Revit API documentation
  - Keyword-based search with relevance scoring
  - Filter by member types (Method, Property, Type, Field, Enum)
  - Configurable result limits (default: 50, max: 500)
  - Case-sensitive and case-insensitive search modes
  - First search loads RevitAPI.xml (~2-3 seconds, ~50,000 entries)
  - Subsequent searches use in-memory cache (< 100ms)
- Added `get_api_doc` tool for retrieving specific API member documentation
  - Exact name lookup (fully qualified or simple name)
  - Fuzzy matching for partial name searches
  - Returns single entry, array of entries, or null
  - Comprehensive documentation: summary, parameters, returns, remarks, examples
- Version aligned with RevitBridge 1.2.0
- Improves AI's ability to discover and use Revit API correctly
- Enables self-guided learning of Revit API without external documentation

### Version 1.1.0
- Added transaction failure handling in RevitBridge
- Automatic transaction rollback on errors with detailed failure information
- Warnings automatically accepted and execution continues
- Failure details included in execute_code response
- Silent error handling (no modal dialogs)

### Version 1.0.2
- Added `take_screenshot` tool for capturing Revit view screenshots
- Support for custom dimensions (width/height)
- Multiple image formats (PNG, JPG, BMP)
- Visual style control (wireframe, shaded, realistic, etc.)
- Option to save to file or return base64-encoded data
- 60-second timeout for screenshot operations

### Version 1.0.1
- Added `get_elements` tool for querying Revit elements by category and/or type name
- Added `get_selected_elements` tool for querying currently selected elements
- Both tools return complete element information including:
  - Element ID, name, category, type, and family
  - Location data (point or curve)
  - Bounding box coordinates
  - Orientation vectors (for walls and family instances)
- Support for wildcard filtering in type names (* and ? patterns)
- Integration with existing RevitBridge element query functionality

### Version 1.0.0
- Initial release using official ModelContextProtocol SDK for .NET
- HTTP transport implementation (Streamable HTTP)
- Implemented tools: `get_status`, `execute_code`
- WebSocket client for RevitBridge communication
- Automatic tool discovery via `[McpServerToolType]` and `[McpServerTool]` attributes
- ASP.NET Core server on http://localhost:3000
