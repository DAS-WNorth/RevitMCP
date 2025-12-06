# Revit WebSocket Bridge Specification

## Overview
The Revit WebSocket Bridge is a plugin that exposes Revit functionality through a local WebSocket server using JSON-RPC 2.0 protocol.

## Server Configuration

### Network Settings
- **Protocol**: WebSocket (ws://)
- **Host**: 127.0.0.1 (localhost only)
- **Port**: 27015 (fixed)
- **Access**: Local connections only, no external access

### Lifecycle
- **Start**: Server starts automatically when Revit application loads (in `App.OnStartup()`)
- **Stop**: Server stops when Revit closes (in `App.OnShutdown()`)
- **Startup Behavior**: Server starts silently without user notification (no popup dialogs)

### Connection Management

#### WebSocket Connection Lifecycle
- Each WebSocket client connection is maintained for the duration of the session
- Clients can connect and disconnect at any time
- Multiple concurrent client connections are supported
- The server does not automatically close connections after requests

#### Client Reconnection
When the RevitBridge server restarts (e.g., Revit closes and reopens), clients must establish a new WebSocket connection. The recommended client implementation includes:

1. **Automatic Reconnection**: Detect closed connections and automatically reconnect
2. **Retry Logic**: Implement automatic retry on connection errors
3. **Transparent Recovery**: Handle reconnection without surfacing errors to end users

**Example Client Behavior**:
```
Request → Connection Closed Error → Reconnect → Retry Request → Success
```

Clients should dispose of old WebSocket instances and create new ones when reconnecting, as closed WebSocket connections cannot be reopened.

### Error Handling
- **Port Conflict**: If port 27015 is already in use:
  - Display error dialog to user: "RevitBridge: Unable to start WebSocket server. Port 27015 is already in use."
  - Log error to Revit journal/log file
  - Do not start the server
  - Allow Revit to continue loading normally
  - Plugin remains in inactive state

## Protocol

### Message Format
All messages use **JSON-RPC 2.0** specification.

#### Request Format
```json
{
  "jsonrpc": "2.0",
  "id": 1,
  "method": "get_status",
  "params": {}
}
```

#### Success Response Format
```json
{
  "jsonrpc": "2.0",
  "id": 1,
  "result": {
    "revit_version": 2025,
    "plugin_version": "1.0.0"
  }
}
```

#### Error Response Format
```json
{
  "jsonrpc": "2.0",
  "id": 1,
  "error": {
    "code": -32601,
    "message": "Method not found"
  }
}
```

### JSON-RPC Error Codes
- `-32700`: Parse error (invalid JSON)
- `-32600`: Invalid request (not valid JSON-RPC)
- `-32601`: Method not found
- `-32602`: Invalid params
- `-32603`: Internal error

### Custom Error Codes
- `-32001`: Compilation error (code failed to compile)
- `-32002`: Execution error (runtime exception during execution)
- `-32003`: Timeout error (execution exceeded time limit)
- `-32004`: No active document (operation requires an open Revit document)
- `-32005`: View not found (specified view name does not exist)
- `-32006`: Invalid image format (unsupported image format specified)
- `-32007`: File write error (failed to save screenshot to specified path)

## Commands

### get_status

Returns the current status of the Revit application and plugin.

**Method**: `get_status`

**Parameters**: None (empty object `{}`)

**Returns**:
- `revit_version` (integer): Major version number of Revit (e.g., 2025, 2024, 2023)
- `plugin_version` (string): Semantic version of the bridge plugin (e.g., "1.0.0")

**Example Request**:
```json
{
  "jsonrpc": "2.0",
  "id": 1,
  "method": "get_status",
  "params": {}
}
```

**Example Response**:
```json
{
  "jsonrpc": "2.0",
  "id": 1,
  "result": {
    "revit_version": 2025,
    "plugin_version": "1.0.0"
  }
}
```

**Errors**: None (this command always succeeds if server is running)

### execute_code

Dynamically compiles and executes C# code using Roslyn with access to the Revit API.

**Method**: `execute_code`

**Parameters**:
- `code` (string, required): C# code to compile and execute
- `timeout_ms` (integer, optional): Maximum execution time in milliseconds (default: 30000, max: 300000)
- `references` (array of strings, optional): Additional assembly references (default includes Revit API assemblies)

**Returns**:
- `success` (boolean): Whether execution completed without errors
- `output` (string): Standard output from the code execution
- `return_value` (any): The return value from the code (if applicable)
- `execution_time_ms` (integer): Time taken to compile and execute in milliseconds

**Threading Model**:
All code execution happens on Revit's main thread using ExternalEvent to ensure thread safety. The WebSocket command will block until the ExternalEvent completes.

**Security Warning**:
⚠️ This command executes arbitrary code with full Revit API access. Only use on localhost with trusted clients. Consider the following risks:
- Code has full access to file system
- Code can modify or delete Revit model data
- Code can crash Revit if poorly written
- No sandboxing is provided

**Code Execution Context**:
The code is wrapped in a method with the following signature:
```csharp
public object Execute(UIApplication uiapp, Document doc)
{
    // Your code here
}
```

Available variables:
- `uiapp`: UIApplication instance
- `doc`: Active Document (may be null if no document is open)

**Example Request**:
```json
{
  "jsonrpc": "2.0",
  "id": 2,
  "method": "execute_code",
  "params": {
    "code": "return doc != null ? doc.Title : \"No document open\";",
    "timeout_ms": 5000
  }
}
```

**Example Success Response**:
```json
{
  "jsonrpc": "2.0",
  "id": 2,
  "result": {
    "success": true,
    "output": "",
    "return_value": "Project1",
    "execution_time_ms": 245
  }
}
```

**Example Compilation Error Response**:
```json
{
  "jsonrpc": "2.0",
  "id": 2,
  "error": {
    "code": -32001,
    "message": "Compilation error: CS0103: The name 'invalid' does not exist in the current context at line 1"
  }
}
```

**Example Runtime Error Response**:
```json
{
  "jsonrpc": "2.0",
  "id": 2,
  "error": {
    "code": -32002,
    "message": "Execution error: System.NullReferenceException: Object reference not set to an instance of an object."
  }
}
```

**Example Timeout Error Response**:
```json
{
  "jsonrpc": "2.0",
  "id": 2,
  "error": {
    "code": -32003,
    "message": "Timeout error: Code execution exceeded 5000ms limit"
  }
}
```

**Example Code Patterns**:

Get wall count:
```csharp
var collector = new FilteredElementCollector(doc)
    .OfClass(typeof(Wall))
    .WhereElementIsNotElementType();
return collector.Count();
```

Create a wall:
```csharp
using (Transaction trans = new Transaction(doc, "Create Wall"))
{
    trans.Start();

    Level level = new FilteredElementCollector(doc)
        .OfClass(typeof(Level))
        .FirstElement() as Level;

    Line line = Line.CreateBound(
        new XYZ(0, 0, 0),
        new XYZ(10, 0, 0)
    );

    Wall wall = Wall.Create(doc, line, level.Id, false);

    trans.Commit();
    return wall.Id.IntegerValue;
}
```

Query element properties:
```csharp
var walls = new FilteredElementCollector(doc)
    .OfClass(typeof(Wall))
    .WhereElementIsNotElementType()
    .Take(5);

var result = new System.Text.StringBuilder();
foreach (Wall wall in walls)
{
    result.AppendLine($"Wall {wall.Id}: {wall.Name}");
}
return result.ToString();
```

**Errors**:
- `-32001`: Compilation failed (syntax errors, missing references, etc.)
- `-32002`: Runtime exception occurred during execution
- `-32003`: Execution exceeded timeout limit
- `-32602`: Invalid parameters (missing code, invalid timeout, etc.)

### get_elements

Queries elements in the active Revit document and returns information about them.

**Method**: `get_elements`

**Parameters**:
- `category` (string, optional): Filter by Revit category name (e.g., "Walls", "Doors", "Windows")
- `type_name` (string, optional): Filter by type or family name (supports wildcards: * for any characters, ? for single character)

**Returns**:
- `count` (integer): Number of elements returned
- `elements` (array): Array of element objects, each containing:
  - `id` (integer): Element ID
  - `name` (string): Element name
  - `category` (string): Category name
  - `type_name` (string): Element type name
  - `family_name` (string): Family name (if applicable)
  - `type_id` (integer): Element type ID
  - `location` (object, nullable): Location information
    - `type` (string): "point" or "curve" or "none"
    - `point` (object, if type="point"): {x, y, z} coordinates
    - `start` (object, if type="curve"): {x, y, z} start point
    - `end` (object, if type="curve"): {x, y, z} end point
  - `bounding_box` (object, nullable): Bounding box
    - `min` (object): {x, y, z} minimum point
    - `max` (object): {x, y, z} maximum point
  - `orientation` (object, nullable): Orientation vector for Walls - {x, y, z} unit vector pointing toward exterior side
  - `facing_orientation` (object, nullable): Facing orientation for FamilyInstances (doors, windows, etc.) - {x, y, z} unit vector indicating facing direction
  - `hand_orientation` (object, nullable): Hand orientation for FamilyInstances (doors, windows, etc.) - {x, y, z} unit vector perpendicular to facing direction

**Document Requirement**:
⚠️ This command requires an active document to be open in Revit. If no document is open, returns error -32004.

**Example Request (all walls)**:
```json
{
  "jsonrpc": "2.0",
  "id": 3,
  "method": "get_elements",
  "params": {
    "category": "Walls"
  }
}
```

**Example Request (doors with type filter)**:
```json
{
  "jsonrpc": "2.0",
  "id": 4,
  "method": "get_elements",
  "params": {
    "category": "Doors",
    "type_name": "Single*"
  }
}
```

**Example Success Response**:
```json
{
  "jsonrpc": "2.0",
  "id": 3,
  "result": {
    "count": 2,
    "elements": [
      {
        "id": 314317,
        "name": "Basic Wall",
        "category": "Walls",
        "type_name": "Generic - 200mm",
        "family_name": "Basic Wall",
        "type_id": 123456,
        "location": {
          "type": "curve",
          "start": {"x": 0.0, "y": 0.0, "z": 0.0},
          "end": {"x": 10.0, "y": 0.0, "z": 0.0}
        },
        "bounding_box": {
          "min": {"x": 0.0, "y": -0.33, "z": 0.0},
          "max": {"x": 10.0, "y": 0.33, "z": 12.0}
        },
        "orientation": {"x": 0.0, "y": 1.0, "z": 0.0},
        "facing_orientation": null,
        "hand_orientation": null
      },
      {
        "id": 314318,
        "name": "Basic Wall",
        "category": "Walls",
        "type_name": "Generic - 200mm",
        "family_name": "Basic Wall",
        "type_id": 123456,
        "location": {
          "type": "curve",
          "start": {"x": 0.0, "y": 0.0, "z": 0.0},
          "end": {"x": 0.0, "y": 10.0, "z": 0.0}
        },
        "bounding_box": {
          "min": {"x": -0.33, "y": 0.0, "z": 0.0},
          "max": {"x": 0.33, "y": 10.0, "z": 12.0}
        },
        "orientation": {"x": 1.0, "y": 0.0, "z": 0.0},
        "facing_orientation": null,
        "hand_orientation": null
      }
    ]
  }
}
```

**Example Error Response (no document)**:
```json
{
  "jsonrpc": "2.0",
  "id": 3,
  "error": {
    "code": -32004,
    "message": "No active document: A Revit document must be open to query elements"
  }
}
```

**Errors**:
- `-32004`: No active document open
- `-32602`: Invalid parameters (unknown category, invalid filter syntax)
- `-32603`: Internal error during element query

### get_selected_elements

Queries elements that are currently selected by the user in Revit and returns information about them.

**Method**: `get_selected_elements`

**Parameters**: None (empty object `{}`)

**Returns**:
- `count` (integer): Number of selected elements
- `elements` (array): Array of element objects with the same structure as `get_elements`:
  - `id` (integer): Element ID
  - `name` (string): Element name
  - `category` (string): Category name
  - `type_name` (string): Element type name
  - `family_name` (string): Family name (if applicable)
  - `type_id` (integer): Element type ID
  - `location` (object, nullable): Location information
  - `bounding_box` (object, nullable): Bounding box
  - `orientation` (object, nullable): Orientation vector for Walls
  - `facing_orientation` (object, nullable): Facing orientation for FamilyInstances
  - `hand_orientation` (object, nullable): Hand orientation for FamilyInstances

**Document Requirement**:
⚠️ This command requires an active document to be open in Revit. If no document is open, returns error -32004.

**Example Request**:
```json
{
  "jsonrpc": "2.0",
  "id": 5,
  "method": "get_selected_elements",
  "params": {}
}
```

**Example Success Response (with selection)**:
```json
{
  "jsonrpc": "2.0",
  "id": 5,
  "result": {
    "count": 2,
    "elements": [
      {
        "id": 314317,
        "name": "Basic Wall",
        "category": "Walls",
        "type_name": "Generic - 200mm",
        "family_name": "Basic Wall",
        "type_id": 123456,
        "location": {
          "type": "curve",
          "start": {"x": 0.0, "y": 0.0, "z": 0.0},
          "end": {"x": 10.0, "y": 0.0, "z": 0.0}
        },
        "bounding_box": {
          "min": {"x": 0.0, "y": -0.33, "z": 0.0},
          "max": {"x": 10.0, "y": 0.33, "z": 12.0}
        },
        "orientation": {"x": 0.0, "y": 1.0, "z": 0.0},
        "facing_orientation": null,
        "hand_orientation": null
      },
      {
        "id": 314320,
        "name": "Single-Flush",
        "category": "Doors",
        "type_name": "0915 x 2134mm",
        "family_name": "Single-Flush",
        "type_id": 123458,
        "location": {
          "type": "point",
          "point": {"x": 5.0, "y": 0.0, "z": 0.0}
        },
        "bounding_box": {
          "min": {"x": 4.5, "y": -0.15, "z": 0.0},
          "max": {"x": 5.5, "y": 0.15, "z": 7.0}
        },
        "orientation": null,
        "facing_orientation": {"x": 0.0, "y": 1.0, "z": 0.0},
        "hand_orientation": {"x": 1.0, "y": 0.0, "z": 0.0}
      }
    ]
  }
}
```

**Example Success Response (no selection)**:
```json
{
  "jsonrpc": "2.0",
  "id": 5,
  "result": {
    "count": 0,
    "elements": []
  }
}
```

**Example Error Response (no document)**:
```json
{
  "jsonrpc": "2.0",
  "id": 5,
  "error": {
    "code": -32004,
    "message": "No active document: A Revit document must be open to query selected elements"
  }
}
```

**Errors**:
- `-32004`: No active document open
- `-32603`: Internal error during element query

### take_screenshot

Captures a screenshot of a Revit view with optional camera control and visual styling.

**Method**: `take_screenshot`

**Parameters**:
- `view_name` (string, optional): Name of specific view to capture. If omitted, captures active view.
- `width` (integer, optional): Width in pixels. If omitted, uses current viewport size.
- `height` (integer, optional): Height in pixels. If omitted, uses current viewport size.
- `format` (string, optional): Image format - `"png"`, `"jpg"`, or `"bmp"`. Default: `"png"`
- `visual_style` (string, optional): Visual style to apply:
  - `"wireframe"` - Wireframe display
  - `"hidden_line"` - Hidden line display
  - `"shaded"` - Shaded display
  - `"consistent_colors"` - Consistent colors display
  - `"realistic"` - Realistic display
  - `"ray_trace"` - Ray traced display (if available)
  - If omitted, uses view's current visual style
  - **Note**: When using an existing view, visual style change may fail if locked by view template. In this case, current style is used and `visual_style_applied: false` is returned.
- `view_control` (object, optional): Camera position and orientation. When specified, a temporary 3D view is created with these settings (guarantees visual style application):
  - `eye_position` (object, required): Camera location `{x, y, z}` in feet
  - `target_position` (object, required): Look-at target `{x, y, z}` in feet
  - `up_direction` (object, optional): Up vector `{x, y, z}`. Default: `{x: 0, y: 0, z: 1}` (Z-up)
- `output_path` (string, optional): Absolute file path to save screenshot. If omitted, returns base64-encoded image data.

**Returns** (when `output_path` is specified):
- `success` (boolean): Whether screenshot was saved successfully
- `file_path` (string): Absolute path where screenshot was saved
- `width` (integer): Actual width of screenshot in pixels
- `height` (integer): Actual height of screenshot in pixels
- `format` (string): Image format used
- `visual_style_applied` (boolean): Whether requested visual style was successfully applied (only present if `visual_style` was specified)

**Returns** (when `output_path` is NOT specified):
- `success` (boolean): Whether screenshot was captured successfully
- `image_data` (string): Base64-encoded image data
- `width` (integer): Width of screenshot in pixels
- `height` (integer): Height of screenshot in pixels
- `format` (string): Image format used
- `visual_style_applied` (boolean): Whether requested visual style was successfully applied (only present if `visual_style` was specified)

**Document Requirement**:
⚠️ This command requires an active document to be open in Revit. If no document is open, returns error -32004.

**Example Request** (save to file with custom camera):
```json
{
  "jsonrpc": "2.0",
  "id": 1,
  "method": "take_screenshot",
  "params": {
    "width": 1920,
    "height": 1080,
    "format": "png",
    "visual_style": "realistic",
    "view_control": {
      "eye_position": {"x": 50, "y": 50, "z": 20},
      "target_position": {"x": 0, "y": 0, "z": 0}
    },
    "output_path": "C:\\screenshots\\model_view.png"
  }
}
```

**Example Success Response** (file saved):
```json
{
  "jsonrpc": "2.0",
  "id": 1,
  "result": {
    "success": true,
    "file_path": "C:\\screenshots\\model_view.png",
    "width": 1920,
    "height": 1080,
    "format": "png",
    "visual_style_applied": true
  }
}
```

**Example Request** (return base64 from active view):
```json
{
  "jsonrpc": "2.0",
  "id": 2,
  "method": "take_screenshot",
  "params": {
    "width": 800,
    "height": 600,
    "format": "jpg"
  }
}
```

**Example Success Response** (base64 data):
```json
{
  "jsonrpc": "2.0",
  "id": 2,
  "result": {
    "success": true,
    "image_data": "/9j/4AAQSkZJRgABAQEASABIAAD/2wBD...",
    "width": 800,
    "height": 600,
    "format": "jpg"
  }
}
```

**Example Request** (named view with visual style):
```json
{
  "jsonrpc": "2.0",
  "id": 3,
  "method": "take_screenshot",
  "params": {
    "view_name": "3D View 1",
    "visual_style": "shaded",
    "output_path": "C:\\temp\\view.png"
  }
}
```

**Example Success Response** (visual style not applied due to template):
```json
{
  "jsonrpc": "2.0",
  "id": 3,
  "result": {
    "success": true,
    "file_path": "C:\\temp\\view.png",
    "width": 1024,
    "height": 768,
    "format": "png",
    "visual_style_applied": false
  }
}
```

**Example Error Response** (view not found):
```json
{
  "jsonrpc": "2.0",
  "id": 4,
  "error": {
    "code": -32005,
    "message": "View not found: View 'Nonexistent View' does not exist in the document"
  }
}
```

**Example Error Response** (invalid format):
```json
{
  "jsonrpc": "2.0",
  "id": 5,
  "error": {
    "code": -32006,
    "message": "Invalid image format: 'gif' is not supported. Use 'png', 'jpg', or 'bmp'"
  }
}
```

**Example Error Response** (file write error):
```json
{
  "jsonrpc": "2.0",
  "id": 6,
  "error": {
    "code": -32007,
    "message": "File write error: Access denied to path 'C:\\protected\\screenshot.png'"
  }
}
```

**Errors**:
- `-32004`: No active document open
- `-32005`: Specified view not found
- `-32006`: Invalid image format
- `-32007`: Failed to write screenshot file
- `-32602`: Invalid parameters (e.g., invalid view_control values)
- `-32603`: Internal error during screenshot capture

**Implementation Notes**:
- When `view_control` is specified, a temporary 3D view is created, screenshot is taken, then the view is deleted. This ensures visual style can always be applied.
- When using an existing view (via `view_name` or active view), visual style changes may fail if the view is controlled by a view template. The command will succeed with `visual_style_applied: false` in this case.
- Coordinates in `view_control` are in Revit's internal units (feet).
- Base64 image data can be large. For high-resolution screenshots, consider using `output_path` instead.
- The temporary view created for `view_control` does not appear in the user's view list and is automatically cleaned up.

### search_api_docs

Search Revit API XML documentation by keyword to discover relevant methods, properties, types, and other API members.

**Method**: `search_api_docs`

**Parameters**:
- `keyword` (string, required): Search term or phrase to find in API documentation
- `member_types` (array of strings, optional): Filter results by member type. Valid values: `["Method", "Property", "Type", "Field", "Enum"]`. If omitted, all types are searched.
- `limit` (integer, optional): Maximum number of results to return (default: 50, max: 500)
- `case_sensitive` (boolean, optional): Perform case-sensitive search (default: false)

**Returns**:
- `results` (array): Array of matching API documentation entries (see ApiDocEntry structure below)
- `total_matches` (integer): Total number of matches found (before limit applied)
- `returned_count` (integer): Actual number of results returned
- `truncated` (boolean): True if results were limited (total_matches > returned_count)

**Search Behavior**:
- Searches across: member names, summary, parameter descriptions, return descriptions, and remarks
- Relevance scoring: member name matches ranked highest, followed by summary, then other fields
- Results sorted by relevance score
- Supports multi-word keywords (searches for all words)

**ApiDocEntry Structure**:
```json
{
  "member_name": "Autodesk.Revit.DB.Wall.Create",
  "member_type": "Method",
  "simple_name": "Create",
  "declaring_type": "Autodesk.Revit.DB.Wall",
  "summary": "Creates a new wall within the project...",
  "parameters": [
    {
      "name": "document",
      "description": "The document in which the new wall is created."
    },
    {
      "name": "curve",
      "description": "A curve representing the wall's location line."
    }
  ],
  "returns": "The newly created wall.",
  "remarks": "Additional notes about usage...",
  "examples": ["<code example>"],
  "exceptions": [
    {
      "type": "ArgumentException",
      "description": "Thrown when curve is invalid."
    }
  ],
  "signature": "Wall Create(Document, Curve, ElementId, Boolean)"
}
```

**Example Request** (search for wall creation methods):
```json
{
  "jsonrpc": "2.0",
  "id": 1,
  "method": "search_api_docs",
  "params": {
    "keyword": "wall create",
    "member_types": ["Method"],
    "limit": 10
  }
}
```

**Example Response**:
```json
{
  "jsonrpc": "2.0",
  "id": 1,
  "result": {
    "results": [
      {
        "member_name": "Autodesk.Revit.DB.Wall.Create",
        "member_type": "Method",
        "simple_name": "Create",
        "declaring_type": "Autodesk.Revit.DB.Wall",
        "summary": "Creates a new wall within the project using the specified wall type.",
        "parameters": [
          {
            "name": "document",
            "description": "The document in which the new wall is created."
          },
          {
            "name": "curve",
            "description": "A curve representing the wall's location line."
          },
          {
            "name": "levelId",
            "description": "Id of the level on which the wall is to be placed."
          },
          {
            "name": "structural",
            "description": "If set, specifies that the wall is structural."
          }
        ],
        "returns": "The newly created wall.",
        "remarks": null,
        "examples": [],
        "exceptions": [],
        "signature": "Wall Create(Document, Curve, ElementId, Boolean)"
      }
    ],
    "total_matches": 15,
    "returned_count": 1,
    "truncated": true
  }
}
```

**Example Response** (no results):
```json
{
  "jsonrpc": "2.0",
  "id": 2,
  "result": {
    "results": [],
    "total_matches": 0,
    "returned_count": 0,
    "truncated": false
  }
}
```

**Errors**:
- `-32602`: Invalid parameters (e.g., invalid member_type value, limit out of range)
- `-32603`: Internal error (e.g., failed to load or parse RevitAPI.xml)

**Performance Notes**:
- First search request triggers XML documentation loading (~2-3 seconds)
- Subsequent searches use cached data (~50-100ms)
- Cache persists for the Revit session lifetime
- Search is performed in-memory after initial load

**Implementation Notes**:
- Documentation is loaded from `RevitAPI.xml` located in the Revit installation directory
- Multi-version support: automatically uses the correct XML file for the current Revit version
- Null fields in ApiDocEntry indicate no documentation available for that field
- Arrays are empty `[]` if no items, never null

### get_api_doc

Retrieve complete API documentation for a specific member by its fully qualified name.

**Method**: `get_api_doc`

**Parameters**:
- `member_name` (string, required): Fully qualified member name (e.g., `"Autodesk.Revit.DB.Wall.Create"`) or simple name (e.g., `"Create"`)
- `fuzzy_match` (boolean, optional): Allow partial name matching if exact match not found (default: false)

**Returns**:
- Single `ApiDocEntry` object if found
- `null` if not found and fuzzy_match is false
- Array of matches if fuzzy_match is true and multiple matches found

**Lookup Behavior**:
- Exact match: Returns the first exact match for the fully qualified name
- Fuzzy match: Searches for partial matches in member names
- Case-insensitive comparison

**Example Request** (exact match):
```json
{
  "jsonrpc": "2.0",
  "id": 1,
  "method": "get_api_doc",
  "params": {
    "member_name": "Autodesk.Revit.DB.Wall.Create"
  }
}
```

**Example Response** (found):
```json
{
  "jsonrpc": "2.0",
  "id": 1,
  "result": {
    "member_name": "Autodesk.Revit.DB.Wall.Create",
    "member_type": "Method",
    "simple_name": "Create",
    "declaring_type": "Autodesk.Revit.DB.Wall",
    "summary": "Creates a new wall within the project using the specified wall type.",
    "parameters": [
      {
        "name": "document",
        "description": "The document in which the new wall is created."
      }
    ],
    "returns": "The newly created wall.",
    "remarks": null,
    "examples": [],
    "exceptions": [],
    "signature": "Wall Create(Document, Curve, ElementId, Boolean)"
  }
}
```

**Example Response** (not found):
```json
{
  "jsonrpc": "2.0",
  "id": 2,
  "result": null
}
```

**Example Request** (fuzzy match):
```json
{
  "jsonrpc": "2.0",
  "id": 3,
  "method": "get_api_doc",
  "params": {
    "member_name": "Wall.Create",
    "fuzzy_match": true
  }
}
```

**Example Response** (fuzzy match - multiple results):
```json
{
  "jsonrpc": "2.0",
  "id": 3,
  "result": [
    {
      "member_name": "Autodesk.Revit.DB.Wall.Create",
      "member_type": "Method",
      "simple_name": "Create",
      "summary": "Creates a new wall...",
      ...
    },
    {
      "member_name": "Autodesk.Revit.DB.CurtainGridLine.Create",
      "member_type": "Method",
      "simple_name": "Create",
      "summary": "Creates a curtain grid line...",
      ...
    }
  ]
}
```

**Errors**:
- `-32602`: Invalid parameters (e.g., empty member_name)
- `-32603`: Internal error (e.g., failed to load or parse RevitAPI.xml)

**Use Cases**:
- Get detailed parameter information before calling a method
- Understand return types and exception conditions
- View code examples from XML documentation
- Lookup property descriptions and valid values

**Performance Notes**:
- Uses the same cache as `search_api_docs`
- First call may trigger XML load (~2-3 seconds)
- Subsequent calls are fast (~1-5ms)

## Transaction Failure Handling

### Overview

When transactions in Revit modify the model, they can generate warnings or errors that normally require user interaction through dialog boxes. Without proper handling, these dialogs block the RevitBridge from responding, causing:
- Revit becomes unresponsive until a user manually clicks through dialogs
- MCP clients don't receive information about failures
- Transactions may be undone by the user without the MCP client knowing
- Timeout errors in the MCP client while Revit waits for user input

To address this, RevitBridge implements automatic failure handling that:
1. **Captures** all transaction failures without blocking
2. **Automatically resolves** failures based on severity
3. **Reports** detailed failure information back to MCP clients
4. **Prevents** Revit dialog boxes from blocking execution

### Implementation

#### Event Handler Registration

In `App.cs`, the `OnStartup` method registers a global failures processing handler:

```csharp
public Result OnStartup(UIControlledApplication application)
{
    // ... existing startup code ...

    // Register global failures processing handler
    application.ControlledApplication.FailuresProcessing += App_FailuresProcessing;

    // ... rest of startup ...
}
```

#### Failure Processing Handler

The `App_FailuresProcessing` method handles all transaction failures:

```csharp
private void App_FailuresProcessing(object sender, FailuresProcessingEventArgs e)
{
    FailuresAccessor accessor = e.GetFailuresAccessor();

    // Collect all failure information
    var failures = new List<FailureInfo>();

    foreach (FailureMessageAccessor failure in accessor.GetFailureMessages())
    {
        var failureInfo = new FailureInfo
        {
            Severity = failure.GetSeverity().ToString(),
            Description = failure.GetDescriptionText(),
            FailureDefinitionId = failure.GetFailureDefinitionId().Guid.ToString(),
            FailingElementIds = failure.GetFailingElementIds()
                .Select(id => id.IntegerValue)
                .ToList(),
            AdditionalElementIds = failure.GetAdditionalElementIds()
                .Select(id => id.IntegerValue)
                .ToList()
        };

        failures.Add(failureInfo);
    }

    // Store failures in thread-local storage for inclusion in response
    CurrentRequestFailures.Value = failures;

    // Automatic resolution based on severity
    bool hasErrors = failures.Any(f => f.Severity == "Error");

    if (hasErrors)
    {
        // Roll back transaction if there are errors
        e.SetProcessingResult(FailureProcessingResult.ProceedWithRollBack);
    }
    else
    {
        // Accept warnings and continue
        accessor.DeleteAllWarnings();
        e.SetProcessingResult(FailureProcessingResult.Continue);
    }
}
```

#### Thread-Local Storage

Failures are stored in thread-local storage so they can be included in the execute_code response:

```csharp
private static ThreadLocal<List<FailureInfo>> CurrentRequestFailures =
    new ThreadLocal<List<FailureInfo>>(() => new List<FailureInfo>());
```

#### Including Failures in Response

The `ExecuteCodeHandler` checks for failures after code execution and includes them in the response:

```csharp
// After code execution completes
var failures = CurrentRequestFailures.Value ?? new List<FailureInfo>();
bool transactionRolledBack = failures.Any(f => f.Severity == "Error");

var result = new
{
    success = !transactionRolledBack,
    output = output,
    return_value = returnValue,
    execution_time_ms = executionTime,
    failures = failures.Count > 0 ? failures : null,
    transaction_rolled_back = transactionRolledBack
};

// Clear failures for next request
CurrentRequestFailures.Value = new List<FailureInfo>();
```

### Failure Resolution Policy

| Severity | Action | Transaction Result |
|----------|--------|-------------------|
| Warning | Auto-accept | Committed with warnings |
| Error | Auto-rollback | Rolled back |

This policy ensures:
- **Warnings** are logged but don't block execution (e.g., overlapping elements, minor geometry issues)
- **Errors** prevent invalid data from being committed (e.g., constraint violations, failed operations)
- **No user interaction required** - all failures handled automatically

### Updated execute_code Response Format

When failures occur, the response includes additional fields:

#### Success with Warnings

```json
{
  "jsonrpc": "2.0",
  "id": 2,
  "result": {
    "success": true,
    "output": "",
    "return_value": "Wall created",
    "execution_time_ms": 245,
    "failures": [
      {
        "severity": "Warning",
        "description": "Highlighted walls overlap. One of them may be ignored when Revit finds room boundaries.",
        "failure_definition_id": "e0c3d4a0-1d4e-4c4a-9f3e-7c8b9a0e1f2d",
        "failing_element_ids": [314159, 314160],
        "additional_element_ids": []
      }
    ],
    "transaction_rolled_back": false
  }
}
```

#### Failure with Errors (Transaction Rolled Back)

```json
{
  "jsonrpc": "2.0",
  "id": 3,
  "result": {
    "success": false,
    "output": "",
    "return_value": null,
    "execution_time_ms": 189,
    "failures": [
      {
        "severity": "Error",
        "description": "Can't create wall. Wall's centerline is too short.",
        "failure_definition_id": "a1b2c3d4-5e6f-7a8b-9c0d-1e2f3a4b5c6d",
        "failing_element_ids": [],
        "additional_element_ids": []
      }
    ],
    "transaction_rolled_back": true
  }
}
```

#### Success with No Failures

When no failures occur, the `failures` field is omitted:

```json
{
  "jsonrpc": "2.0",
  "id": 4,
  "result": {
    "success": true,
    "output": "",
    "return_value": "Operations completed",
    "execution_time_ms": 156,
    "transaction_rolled_back": false
  }
}
```

### FailureInfo Object Structure

Each failure in the `failures` array contains:

- `severity` (string): "Warning" or "Error"
- `description` (string): Human-readable description of the failure
- `failure_definition_id` (string): GUID identifying the specific failure type
- `failing_element_ids` (array of integers): IDs of elements that caused the failure
- `additional_element_ids` (array of integers): IDs of related elements (e.g., elements that would be affected)

### MCP Client Guidance

When MCP clients receive failures:

1. **Warnings with success=true**:
   - Transaction was committed successfully
   - Warnings indicate potential issues but model is valid
   - Client can present warnings to user or log them
   - Consider whether to retry with modifications or accept the result

2. **Errors with success=false**:
   - Transaction was rolled back
   - No changes were made to the model
   - Client should analyze the error and either:
     - Modify the code to fix the issue
     - Report the error to the user
     - Attempt an alternative approach

3. **Element IDs in failures**:
   - Use `failing_element_ids` to identify problematic elements
   - Can query these elements with `get_elements` for more context
   - Use for targeted fixes or to highlight issues to users

### Benefits

- **No blocking dialogs**: Revit never shows failure dialogs that require user interaction
- **Complete information**: MCP clients receive full details about all failures
- **Automatic safety**: Errors are automatically rolled back to prevent invalid data
- **Informed decisions**: Clients can make intelligent decisions based on failure information
- **Transparent behavior**: Clients know exactly what happened (committed with warnings vs. rolled back)

## Future Extensibility

This specification intentionally keeps the scope minimal. Future versions may add:
- Additional commands for Revit operations
- Support for Model Context Protocol (MCP)
- Async notifications for Revit events
- Configurable failure handling policies

For now, the focus is on establishing a working WebSocket connection with robust failure handling.

## Version
Specification Version: 1.2.0

## Changelog

### Version 1.2.0
- **Major feature**: Added API documentation search capabilities
- New commands for discovering and exploring Revit API documentation:
  - `search_api_docs`: Search XML documentation by keyword with relevance scoring
  - `get_api_doc`: Retrieve complete documentation for specific members
- Features:
  - Search across member names, summaries, parameters, returns, and remarks
  - Filter by member type (Method, Property, Type, Field, Enum)
  - Configurable result limits with total match count
  - Fuzzy matching support for member lookups
  - Hybrid caching strategy (load on first use, cache for session)
  - Multi-version support (automatically uses correct RevitAPI.xml for Revit version)
- Performance: ~2-3 second initial load, <100ms subsequent searches
- Enables MCP clients to write better code with access to full API documentation

### Version 1.1.0
- **Major feature**: Added automatic transaction failure handling
- New global `FailuresProcessing` event handler in `App.cs`
- Failures are automatically captured and returned to MCP clients
- Automatic resolution policy: warnings accepted, errors rolled back
- Enhanced `execute_code` response format with new fields:
  - `failures`: Array of failure information (warnings and errors)
  - `transaction_rolled_back`: Boolean indicating if transaction was rolled back
- Each failure includes: severity, description, failure ID, and affected element IDs
- Eliminates blocking Revit dialog boxes during API operations
- Provides complete failure information for MCP clients to make informed decisions

### Version 1.0.5
- Added orientation properties to `get_elements` and `get_selected_elements` commands
- New fields in element objects:
  - `orientation`: XYZ vector for Walls pointing toward exterior side
  - `facing_orientation`: XYZ vector for FamilyInstances (doors, windows, etc.) indicating facing direction
  - `hand_orientation`: XYZ vector for FamilyInstances perpendicular to facing direction
- Orientation fields are nullable - only populated for element types that support orientation

### Version 1.0.4
- Added `take_screenshot` command for capturing view screenshots
- Support for custom camera positioning with `view_control` parameter
- Optional visual style control (wireframe, shaded, realistic, etc.)
- Returns base64-encoded image or saves to file
- Graceful handling of view template constraints on visual styles
- Added custom error codes -32005 (view not found), -32006 (invalid format), -32007 (file write error)

### Version 1.0.3
- Added `get_selected_elements` command for querying currently selected elements
- Returns the same element information as `get_elements` for user selection

### Version 1.0.2
- Added `get_elements` command for querying Revit elements
- Support for filtering by category and type/family name
- Returns element properties: ID, name, category, type, family, location, and bounding box
- Added custom error code -32004 for missing active document

### Version 1.0.1
- Added `execute_code` command with Roslyn runtime compilation
- Added custom error codes for compilation, execution, and timeout errors
- Added threading model documentation (ExternalEvent requirement)
- Added security warnings and example code patterns

### Version 1.0.0
- Initial release with `get_status` command
- WebSocket server on port 27015
- JSON-RPC 2.0 protocol support
