# Plan: Add API Documentation Tools to RevitMCP

## Overview

Add two new MCP tools to the RevitMCP server that expose the Revit API documentation search functionality implemented in RevitBridge. These tools will allow MCP clients (like Claude Code) to search and retrieve Revit API documentation through natural language.

## Current Architecture

```
Claude Code (MCP Client)
    ↕ HTTP (MCP Protocol)
RevitMCP Server (ASP.NET Core, port 3000)
    - Uses ModelContextProtocol SDK for .NET
    - Tools auto-discovered via attributes
    - Forwards requests to RevitBridge via WebSocket
    ↕ WebSocket (JSON-RPC 2.0)
RevitBridge Plugin (port 27015)
    - Handles: get_status, execute_code, get_elements, get_selected_elements, take_screenshot
    - NEW: search_api_docs, get_api_doc
    ↕ Revit API
Revit Application
```

## Goals

1. Add `search_api_docs` MCP tool
2. Add `get_api_doc` MCP tool
3. Maintain consistent parameter naming between MCP and RevitBridge
4. Provide proper error handling and validation
5. Add comprehensive documentation/descriptions for Claude

## Implementation Tasks

### 1. Review Existing Tool Pattern

**File**: `C:\Projects\RevitMCPTest\RevitMCP\RevitTools.cs`

Examine existing tools to understand:
- How MCP tools are declared (attributes, methods)
- Parameter validation patterns
- WebSocket communication pattern
- Error handling approach
- Return value serialization

### 2. Add SearchApiDocs Tool

**Location**: `RevitMCP\RevitTools.cs`

**Method Signature**:
```csharp
[McpTool("search_api_docs")]
public async Task<McpToolResponse> SearchApiDocs(
    [McpToolParameter("keyword", "Search term or phrase to find in API documentation")]
    string keyword,

    [McpToolParameter("member_types", "Optional array of member types to filter: Method, Property, Type, Field, Enum")]
    string[]? memberTypes = null,

    [McpToolParameter("limit", "Maximum number of results to return (default: 50, max: 500)")]
    int? limit = null,

    [McpToolParameter("case_sensitive", "Whether search should be case-sensitive (default: false)")]
    bool? caseSensitive = null
)
```

**Implementation Steps**:
1. Validate required `keyword` parameter
2. Validate optional parameters (limit range, member_types values)
3. Build JSON-RPC request matching RevitBridge format
4. Send via WebSocket using existing connection pattern
5. Parse response and handle errors
6. Return McpToolResponse with formatted results

**Response Format**:
```json
{
  "results": [
    {
      "member_name": "...",
      "member_type": "...",
      "simple_name": "...",
      "declaring_type": "...",
      "summary": "...",
      "parameters": [...],
      "returns": "...",
      "signature": "..."
    }
  ],
  "total_matches": 2713,
  "returned_count": 50,
  "truncated": true
}
```

### 3. Add GetApiDoc Tool

**Location**: `RevitMCP\RevitTools.cs`

**Method Signature**:
```csharp
[McpTool("get_api_doc")]
public async Task<McpToolResponse> GetApiDoc(
    [McpToolParameter("member_name", "Fully qualified member name (e.g., 'Autodesk.Revit.DB.Wall.Create')")]
    string memberName,

    [McpToolParameter("fuzzy_match", "Enable fuzzy matching to find partial matches (default: false)")]
    bool? fuzzyMatch = null
)
```

**Implementation Steps**:
1. Validate required `member_name` parameter
2. Build JSON-RPC request
3. Send via WebSocket
4. Handle three response types:
   - Single entry (exact match or single fuzzy match)
   - Array of entries (multiple fuzzy matches)
   - null (no matches found)
5. Return appropriate McpToolResponse

**Response Formats**:
- **Exact match**: Single ApiDocEntry object
- **Multiple fuzzy matches**: Array of ApiDocEntry objects
- **No match**: null result

### 4. WebSocket Communication Pattern

Based on existing tools, the pattern should be:

```csharp
// Build request
var request = new
{
    jsonrpc = "2.0",
    id = GetNextRequestId(),
    method = "search_api_docs",  // or "get_api_doc"
    @params = new
    {
        keyword = keyword,
        member_types = memberTypes,
        limit = limit,
        case_sensitive = caseSensitive
    }
};

// Send and receive
var response = await SendWebSocketRequest(request);

// Parse response
if (response.error != null)
{
    return McpToolResponse.Error($"Error: {response.error.message}");
}

return McpToolResponse.Success(response.result);
```

### 5. Error Handling

Handle errors from multiple sources:

1. **Parameter Validation Errors**:
   - Empty keyword
   - Invalid member_types values
   - limit out of range (1-500)

2. **WebSocket Errors**:
   - Connection failed
   - Timeout
   - Invalid response format

3. **RevitBridge Errors**:
   - RevitAPI.xml not found (error code -32603)
   - Internal errors (error code -32603)
   - Invalid params (error code -32602)

**Error Response Pattern**:
```csharp
return McpToolResponse.Error($"Failed to search API docs: {error.message}");
```

### 6. Documentation & Descriptions

Add comprehensive descriptions for Claude Code to understand when and how to use these tools:

**search_api_docs description**:
```
Search the Revit API documentation by keyword. Returns matching types, methods, properties,
and other API members with relevance scoring. Use this to discover available Revit API
functionality, find methods to accomplish tasks, or understand API structure. Results
include summaries, parameters, return types, and examples where available.
```

**get_api_doc description**:
```
Get detailed documentation for a specific Revit API member by name. Use exact fully-qualified
names (e.g., 'Autodesk.Revit.DB.Wall.Create') or enable fuzzy_match to find partial matches.
Returns comprehensive documentation including summary, parameters, return type, exceptions,
remarks, and examples. Returns null if member is not found.
```

### 7. Parameter Mapping

Ensure consistent naming between MCP and RevitBridge:

| MCP Parameter | RevitBridge Parameter | Notes |
|---------------|----------------------|-------|
| keyword | keyword | Required string |
| member_types | member_types | Optional string[] |
| limit | limit | Optional int (1-500) |
| case_sensitive | case_sensitive | Optional bool |
| member_name | member_name | Required string |
| fuzzy_match | fuzzy_match | Optional bool |

Use snake_case for JSON property names to match RevitBridge convention.

### 8. Testing Strategy

**Manual Testing**:
1. Test search_api_docs with various keywords
2. Test with different filters and limits
3. Test case-sensitive vs insensitive
4. Test get_api_doc with exact names
5. Test get_api_doc with fuzzy matching
6. Test error cases (empty params, invalid values)

**Integration Testing**:
1. Use MCP client to call tools
2. Verify Claude Code can use tools effectively
3. Test with realistic queries Claude would make

**Test Cases**:
```
search_api_docs:
- "wall create" → Should return Wall.Create methods
- "element" with limit=5 → Should return 5 results
- "Document" case_sensitive=true → Case-sensitive results
- "xyznonexistent" → Should return empty results

get_api_doc:
- "Autodesk.Revit.DB.Wall" → Wall class documentation
- "Wall.Create" fuzzy=true → Array of Create methods
- "NonExistent123" → null result
```

### 9. Code Organization

**Files to modify**:
1. `RevitMCP\RevitTools.cs` - Add new tool methods
2. Potentially `RevitMCP\WebSocketClient.cs` - If connection logic needs updates
3. Update any configuration or registration if needed

**Classes/Methods to add**:
- `SearchApiDocs()` method
- `GetApiDoc()` method
- Helper methods for parameter validation if needed

### 10. Connection Resilience

Leverage existing WebSocket connection resilience:
- Automatic reconnection on connection errors
- Request retry logic
- Transparent error recovery

Ensure new tools use the same connection pattern as existing tools.

## Success Criteria

1. ✅ `search_api_docs` tool successfully searches Revit API documentation
2. ✅ `get_api_doc` tool successfully retrieves specific API member docs
3. ✅ Tools appear in MCP tool list for Claude Code
4. ✅ Claude Code can discover and use tools naturally
5. ✅ Error handling provides clear messages to Claude
6. ✅ All test cases pass
7. ✅ Documentation is clear and helpful for AI usage
8. ✅ Performance is acceptable (< 3 seconds for first search, < 100ms for subsequent)

## Performance Considerations

- First search triggers XML load (~2-3 seconds) - acceptable latency
- Subsequent searches use cache (< 100ms) - excellent performance
- WebSocket communication adds minimal overhead
- Large result sets handled via proper serialization

## Future Enhancements

1. **Caching on MCP side**: Cache frequently requested documentation locally
2. **Batch lookups**: Allow multiple member lookups in single request
3. **Related members**: Suggest related API members based on search
4. **Code examples**: Extract code examples from documentation
5. **Version awareness**: Handle different Revit version documentation

## Implementation Order

1. **Phase 1**: Review existing tool patterns (30 min)
2. **Phase 2**: Implement `search_api_docs` tool (1 hour)
3. **Phase 3**: Implement `get_api_doc` tool (45 min)
4. **Phase 4**: Testing and error handling (1 hour)
5. **Phase 5**: Documentation and refinement (30 min)

**Total estimated time**: 3-4 hours

## Questions to Resolve

1. Should we add any MCP-specific validation beyond what RevitBridge does?
2. Do we want to transform/format the results for better Claude consumption?
3. Should we add convenience parameters (e.g., "recent" to show recently added APIs)?
4. Do we need rate limiting or caching at the MCP level?

## Notes

- MCP tools are the primary interface for Claude Code to interact with Revit
- Good descriptions and parameter documentation are crucial for AI usage
- Error messages should be clear and actionable
- Response format should be easy for Claude to parse and present to user
