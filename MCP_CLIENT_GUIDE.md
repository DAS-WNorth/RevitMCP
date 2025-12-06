# RevitMCP Client Integration Guide

This guide explains how to connect any MCP-compatible AI agent to the RevitMCP server to interact with Autodesk Revit.

## Overview

RevitMCP is a Model Context Protocol (MCP) server that provides AI agents with the ability to interact with Autodesk Revit through natural language commands. The system uses a two-tier architecture:

```
Your AI Agent (MCP Client)
    ↕ HTTP (MCP Protocol)
RevitMCP Server (http://localhost:3000)
    ↕ WebSocket (JSON-RPC 2.0)
RevitBridge Plugin (localhost:27015)
    ↕ Revit API
Autodesk Revit 2025
```

## Prerequisites

Before connecting your AI agent to RevitMCP, ensure:

1. **Autodesk Revit 2025** is installed and running
2. **RevitBridge plugin** is installed and loaded in Revit
   - Located at: `%APPDATA%\Autodesk\Revit\Addins\2025\RevitBridge\`
   - Automatically starts a WebSocket server on port 27015
3. **RevitMCP server** is running
   - Located at: `C:\Projects\RevitMCPTest\RevitMCP\`
   - Runs on: `http://localhost:3000`
   - Implements the Model Context Protocol over HTTP

## Starting the System

### 1. Start Revit
Launch Autodesk Revit 2025. The RevitBridge plugin will automatically load and start the WebSocket server.

### 2. Start RevitMCP Server
Open a terminal and navigate to the RevitMCP directory:
```bash
cd C:\Projects\RevitMCPTest\RevitMCP
dotnet run
```

You should see output indicating the server is listening on `http://localhost:3000`.

### 3. Verify Connection
The RevitMCP server will attempt to connect to RevitBridge on startup. If successful, you're ready to connect your AI agent.

## MCP Client Configuration

### For Claude Code and Compatible Clients

Create or update your `.mcp.json` configuration file in your project directory (e.g., `C:\Projects\CodexRevitMCP\.mcp.json`):

```json
{
  "mcpServers": {
    "revit": {
      "command": "node",
      "args": [],
      "url": "http://localhost:3000/mcp",
      "transport": "stdio"
    }
  }
}
```

**Note:** The RevitMCP server uses HTTP transport, not stdio. The exact configuration may vary depending on your MCP client implementation.

### For Custom MCP Clients

If you're implementing a custom MCP client, connect to:
- **URL:** `http://localhost:3000/mcp`
- **Protocol:** Model Context Protocol over HTTP
- **Content-Type:** `application/json`

Example connection request:
```http
POST http://localhost:3000/mcp HTTP/1.1
Content-Type: application/json

{
  "jsonrpc": "2.0",
  "id": 1,
  "method": "tools/list",
  "params": {}
}
```

## Available MCP Tools

The RevitMCP server exposes the following tools:

### 1. `get_status`
Get Revit version and plugin information.

**Parameters:** None

**Example:**
```json
{
  "name": "get_status",
  "arguments": {}
}
```

**Returns:**
```json
{
  "revit_version": 2025,
  "plugin_version": "1.0.0.0"
}
```

### 2. `execute_code`
Execute C# code dynamically with full Revit API access.

**Parameters:**
- `code` (string, required): C# code to execute
- `timeout_ms` (integer, optional): Execution timeout in milliseconds (default: 10000)

**Available Variables:**
- `doc` - Current Revit Document
- `uiapp` - UIApplication instance
  - Access Application via `uiapp.Application`

**Important Notes:**
- **Do NOT use** `using` statements at the top of code blocks (causes compilation errors)
- **Use fully qualified namespaces** instead (e.g., `Autodesk.Revit.DB.Wall`)
- **Capture element IDs BEFORE committing transactions**
- Use `return` to return values

**Example:**
```json
{
  "name": "execute_code",
  "arguments": {
    "code": "return doc.Title;",
    "timeout_ms": 10000
  }
}
```

**Returns:**
```json
{
  "success": true,
  "output": "",
  "return_value": "MyProject",
  "execution_time_ms": 45
}
```

**Example - Creating Elements:**
```csharp
// Get wall type
var wallType = new Autodesk.Revit.DB.FilteredElementCollector(doc)
    .OfCategory(Autodesk.Revit.DB.BuiltInCategory.OST_Walls)
    .WhereElementIsElementType()
    .FirstElement();

// Create wall
var level = new Autodesk.Revit.DB.FilteredElementCollector(doc)
    .OfClass(typeof(Autodesk.Revit.DB.Level))
    .FirstElement() as Autodesk.Revit.DB.Level;

var start = new Autodesk.Revit.DB.XYZ(0, 0, 0);
var end = new Autodesk.Revit.DB.XYZ(10, 0, 0);
var line = Autodesk.Revit.DB.Line.CreateBound(start, end);

int wallId = -1;

using (var trans = new Autodesk.Revit.DB.Transaction(doc, "Create Wall"))
{
    trans.Start();
    var wall = Autodesk.Revit.DB.Wall.Create(doc, line, wallType.Id, level.Id, 10, 0, false, false);
    wallId = wall.Id.IntegerValue; // Capture ID BEFORE commit
    trans.Commit();
}

return $"Created wall ID: {wallId}";
```

### 3. `get_elements`
Query elements by category and/or type name with filtering.

**Parameters:**
- `category` (string, optional): Revit category name (e.g., "Walls", "Doors", "Windows")
- `type_name` (string, optional): Filter by type/family name with wildcard support (* for any characters, ? for single character)

**Example:**
```json
{
  "name": "get_elements",
  "arguments": {
    "category": "Walls",
    "type_name": "*Brick*"
  }
}
```

**Returns:**
```json
{
  "count": 4,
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
        "start": {"x": 0, "y": 0, "z": 0},
        "end": {"x": 30, "y": 0, "z": 0}
      },
      "bounding_box": {
        "min": {"x": -0.35, "y": -0.35, "z": 0},
        "max": {"x": 30.35, "y": 0.35, "z": 10}
      },
      "orientation": {"x": 0, "y": -1, "z": 0},
      "facing_orientation": null,
      "hand_orientation": null
    }
  ]
}
```

**Orientation Data:**
- `orientation`: For walls - normal vector pointing to the exterior face
- `facing_orientation`: For family instances (doors/windows) - direction the element faces
- `hand_orientation`: For family instances - perpendicular to facing orientation

### 4. `get_selected_elements`
Query elements that are currently selected in Revit.

**Parameters:** None

**Example:**
```json
{
  "name": "get_selected_elements",
  "arguments": {}
}
```

**Returns:** Same format as `get_elements`

### 5. `take_screenshot`
Capture screenshots of Revit views with optional camera control and visual styling.

**Parameters:**
- `view_name` (string, optional): Name of specific view to capture. If omitted, captures active view
- `width` (integer, optional): Width in pixels. If omitted, uses current viewport size
- `height` (integer, optional): Height in pixels. If omitted, uses current viewport size
- `format` (string, optional): Image format: 'png', 'jpg', or 'bmp'. Default: 'png'
- `visual_style` (string, optional): Visual style: 'wireframe', 'hidden_line', 'shaded', 'consistent_colors', 'realistic', 'ray_trace'
- `view_control` (object, optional): Camera position and orientation
  - `eye_position` (object, required): Camera location {x, y, z}
  - `target_position` (object, required): Look-at point {x, y, z}
  - `up_direction` (object, optional): Up vector {x, y, z}
- `output_path` (string, optional): Absolute file path to save screenshot. **Recommended to save to file to avoid large base64 data**

**Example - Save to File (Recommended):**
```json
{
  "name": "take_screenshot",
  "arguments": {
    "output_path": "C:\\Projects\\CodexRevitMCP\\screenshots\\view.png",
    "width": 1920,
    "height": 1080,
    "visual_style": "shaded"
  }
}
```

**Example - Custom Camera:**
```json
{
  "name": "take_screenshot",
  "arguments": {
    "output_path": "C:\\Projects\\CodexRevitMCP\\screenshots\\custom_view.png",
    "width": 1920,
    "height": 1080,
    "visual_style": "shaded",
    "view_control": {
      "eye_position": {"x": 50, "y": 50, "z": 30},
      "target_position": {"x": 0, "y": 0, "z": 5},
      "up_direction": {"x": 0, "y": 0, "z": 1}
    }
  }
}
```

## Best Practices

### Screenshots
**Always save screenshots to a file** rather than returning base64 data. This prevents excessive context usage.

**Recommended:**
```json
{
  "name": "take_screenshot",
  "arguments": {
    "output_path": "C:\\Projects\\CodexRevitMCP\\screenshots\\screenshot.png",
    "width": 1920,
    "height": 1080
  }
}
```

Then read the saved file to view it.

**Avoid:**
```json
{
  "name": "take_screenshot",
  "arguments": {
    "width": 1920,
    "height": 1080
  }
}
```
This returns large base64 image data that uses excessive context.

### Code Execution
1. **Avoid `using` statements** - They cause compilation errors. Use fully qualified namespaces instead.
2. **Capture IDs before committing** - Get element IDs before calling `trans.Commit()`
3. **Handle transactions properly** - Always use `using` blocks for transactions
4. **Return meaningful values** - Use `return` to provide execution results

### Element Placement
When placing hosted elements (doors, windows), ensure:
1. The family symbol is activated: `if (!symbol.IsActive) symbol.Activate();`
2. Capture the element ID before committing the transaction
3. Place elements at least 2 feet from wall corners to avoid conflicts with joined walls

## Common Issues and Solutions

### Issue: "Session not found" error
**Solution:** The MCP session has expired. Reconnect your client to the server.

### Issue: "execute_code" fails with generic error
**Solution:**
- Check if you're using `using` statements (not allowed - use fully qualified namespaces)
- Verify element IDs are valid and elements still exist
- Check transaction state

### Issue: Door/window placement fails
**Solution:**
- Activate the family symbol before placement
- Capture element ID before committing transaction
- Ensure placement location is valid (not too close to corners)
- Check that host wall exists and is not deleted

### Issue: RevitMCP server connection fails
**Solution:**
1. Verify Revit is running with RevitBridge plugin loaded
2. Check that RevitBridge WebSocket server is running on port 27015
3. Restart the RevitMCP server

### Issue: Screenshots use too much context
**Solution:** Always use the `output_path` parameter to save screenshots to files instead of returning base64 data.

## Example Workflows

### Creating a Simple Wall
```json
{
  "name": "execute_code",
  "arguments": {
    "code": "var wallTypes = new Autodesk.Revit.DB.FilteredElementCollector(doc).OfCategory(Autodesk.Revit.DB.BuiltInCategory.OST_Walls).WhereElementIsElementType().ToList(); return wallTypes.Count > 0 ? $\"Found {wallTypes.Count} wall types\" : \"No wall types found\";"
  }
}
```

### Querying All Doors
```json
{
  "name": "get_elements",
  "arguments": {
    "category": "Doors"
  }
}
```

### Taking a Screenshot
```json
{
  "name": "take_screenshot",
  "arguments": {
    "output_path": "C:\\Projects\\CodexRevitMCP\\screenshots\\current_view.png",
    "width": 1920,
    "height": 1080,
    "visual_style": "shaded"
  }
}
```

## Support and Documentation

- **RevitMCP Server Spec:** `C:\Projects\RevitMCPTest\RevitMCP\SPEC.md`
- **RevitBridge Spec:** `C:\Projects\RevitMCPTest\SPEC.md`
- **Project Documentation:** `C:\Projects\RevitMCPTest\CLAUDE.md`

## Connection Checklist

Before attempting to use the MCP tools, verify:

- [ ] Revit 2025 is running
- [ ] RevitBridge plugin is loaded (check Revit External Tools)
- [ ] RevitMCP server is running on http://localhost:3000
- [ ] Your MCP client is configured to connect to http://localhost:3000/mcp
- [ ] A Revit project is open (for execute_code and element operations)

Once all items are checked, you can start interacting with Revit through the MCP tools!
