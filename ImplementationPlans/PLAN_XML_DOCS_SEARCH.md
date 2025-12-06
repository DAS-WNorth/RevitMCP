# RevitBridge XML Documentation Search Feature - Implementation Plan

## Overview
Add capability for MCP clients to search and retrieve Revit API XML documentation to help write better code.

## User Requirements
- **Caching Strategy**: Hybrid - load on first search, cache for subsequent requests
- **Search Scope**: Search across member names, summary, parameters, returns, remarks
- **Result Limits**: Default limit (50) with override, return total count of matches
- **Member Types**: Support all types (methods, properties, classes, enums) with optional filtering

## Data Structures

### 1. RevitApiDocEntry
```csharp
public class RevitApiDocEntry
{
    // Member identification
    public string MemberName { get; set; }          // e.g., "Autodesk.Revit.DB.Wall.Create"
    public string MemberType { get; set; }          // "Method", "Property", "Type", "Field", "Enum"
    public string SimpleName { get; set; }          // e.g., "Create" (extracted from full name)
    public string DeclaringType { get; set; }       // e.g., "Autodesk.Revit.DB.Wall"

    // XML documentation content
    public string Summary { get; set; }             // <summary> content
    public List<ParamDoc> Parameters { get; set; }  // <param> entries
    public string Returns { get; set; }             // <returns> content
    public string Remarks { get; set; }             // <remarks> content
    public List<string> Examples { get; set; }      // <example> content
    public List<ExceptionDoc> Exceptions { get; set; } // <exception> entries

    // Additional metadata
    public string Signature { get; set; }           // Full method signature if applicable
}

public class ParamDoc
{
    public string Name { get; set; }
    public string Description { get; set; }
}

public class ExceptionDoc
{
    public string Type { get; set; }
    public string Description { get; set; }
}
```

### 2. SearchResult
```csharp
public class ApiDocSearchResult
{
    public List<RevitApiDocEntry> Results { get; set; }
    public int TotalMatches { get; set; }           // Total number of matches found
    public int ReturnedCount { get; set; }          // Number actually returned (limited)
    public bool Truncated { get; set; }             // True if results were limited
}
```

## API Functions

### Function 1: search_api_docs
**Purpose**: Search Revit API documentation by keyword

**Parameters**:
- `keyword` (string, required): Search term
- `member_types` (string[], optional): Filter by types ["Method", "Property", "Type", "Field", "Enum"]
- `limit` (int, optional, default: 50): Maximum results to return
- `case_sensitive` (bool, optional, default: false): Case-sensitive search

**Returns**: `ApiDocSearchResult`

**Example**:
```json
{
  "keyword": "wall create",
  "member_types": ["Method"],
  "limit": 10
}
```

**Search Algorithm**:
1. Tokenize keyword into words
2. Search in member name, summary, parameters, returns, remarks
3. Score results by relevance:
   - Member name match: highest priority
   - Summary match: high priority
   - Parameter/returns/remarks match: medium priority
4. Filter by member_types if specified
5. Sort by relevance score
6. Apply limit and return

### Function 2: get_api_doc
**Purpose**: Get documentation for a specific member by exact name

**Parameters**:
- `member_name` (string, required): Fully qualified member name or simple name
- `fuzzy_match` (bool, optional, default: false): Allow partial matching if exact match not found

**Returns**: `RevitApiDocEntry` or null if not found

**Example**:
```json
{
  "member_name": "Autodesk.Revit.DB.Wall.Create",
  "fuzzy_match": false
}
```

## Implementation Components

### 1. ApiDocumentationCache (new class)
**Responsibilities**:
- Load and parse RevitAPI.xml on first access
- Cache parsed documentation entries
- Provide search and lookup functionality
- Handle multi-version support

**Key Methods**:
```csharp
public class ApiDocumentationCache
{
    private static Dictionary<string, RevitApiDocEntry> _cache = null;
    private static object _lock = new object();
    private static string _revitVersion = null;

    public static void Initialize(string revitVersion)
    public static ApiDocSearchResult Search(string keyword, string[] memberTypes, int limit, bool caseSensitive)
    public static RevitApiDocEntry GetDocumentation(string memberName, bool fuzzyMatch)

    private static void LoadAndParseXml(string xmlPath)
    private static string GetXmlPath(string revitVersion)
    private static RevitApiDocEntry ParseMemberNode(XmlNode memberNode)
    private static string ExtractMemberType(string memberName)
    private static string ExtractSimpleName(string memberName)
}
```

### 2. WebSocket Server Integration
**Add new handlers**:
- `HandleSearchApiDocs(JsonElement paramsElement)`
- `HandleGetApiDoc(JsonElement paramsElement)`

**JSON-RPC Methods**:
- `search_api_docs`
- `get_api_doc`

### 3. Multi-Version Support

**XML Path Resolution**:
```csharp
private static string GetXmlPath(string revitVersion)
{
    // Get Revit installation directory
    string revitDir = $@"C:\Program Files\Autodesk\Revit {revitVersion}";
    string xmlPath = Path.Combine(revitDir, "RevitAPI.xml");

    if (!File.Exists(xmlPath))
    {
        throw new FileNotFoundException($"RevitAPI.xml not found at {xmlPath}");
    }

    return xmlPath;
}
```

**Version Detection**:
```csharp
// In App.cs OnStartup
string revitVersion = a.ControlledApplication.VersionNumber; // e.g., "2025"
ApiDocumentationCache.Initialize(revitVersion);
```

## XML Parsing Strategy

### Member Name Format
XML uses special prefixes:
- `M:` - Methods
- `T:` - Types (classes, interfaces, enums)
- `P:` - Properties
- `F:` - Fields
- `E:` - Events

### Example XML Structure
```xml
<member name="M:Autodesk.Revit.DB.Wall.Create(Autodesk.Revit.DB.Document,Autodesk.Revit.DB.Curve,Autodesk.Revit.DB.ElementId,System.Boolean)">
  <summary>
    Creates a new wall within the project using the specified wall type.
  </summary>
  <param name="document">The document in which the new wall is created.</param>
  <param name="curve">A curve representing the wall's location line.</param>
  <param name="levelId">Id of the level on which the wall is to be placed.</param>
  <param name="structural">If set, specifies that the wall is structural.</param>
  <returns>The newly created wall.</returns>
  <exception cref="T:Autodesk.Revit.Exceptions.ArgumentException">...</exception>
</member>
```

### Parsing Implementation
```csharp
private static RevitApiDocEntry ParseMemberNode(XmlNode memberNode)
{
    string fullName = memberNode.Attributes["name"]?.Value;
    if (string.IsNullOrEmpty(fullName)) return null;

    var entry = new RevitApiDocEntry
    {
        MemberName = fullName.Substring(2), // Remove "M:", "T:", etc.
        MemberType = ExtractMemberType(fullName),
        SimpleName = ExtractSimpleName(fullName),
        DeclaringType = ExtractDeclaringType(fullName),

        Summary = memberNode.SelectSingleNode("summary")?.InnerText?.Trim(),
        Returns = memberNode.SelectSingleNode("returns")?.InnerText?.Trim(),
        Remarks = memberNode.SelectSingleNode("remarks")?.InnerText?.Trim(),

        Parameters = ParseParameters(memberNode),
        Examples = ParseExamples(memberNode),
        Exceptions = ParseExceptions(memberNode)
    };

    return entry;
}
```

## Assembly References

**Add to CodeExecutor.cs references**:
```csharp
// For XML parsing
MetadataReference.CreateFromFile(typeof(System.Xml.XmlDocument).Assembly.Location),
MetadataReference.CreateFromFile(Assembly.Load("System.Xml.ReaderWriter").Location),
```

## Implementation Steps

### Phase 1: Core Infrastructure
1. ✅ Create `RevitApiDocEntry.cs` with data structures
2. ✅ Create `ApiDocumentationCache.cs` with caching logic
3. ✅ Add XML assembly references to CodeExecutor
4. ✅ Implement XML loading and parsing
5. ✅ Test parsing with sample members

### Phase 2: Search Implementation
6. ✅ Implement keyword search algorithm
7. ✅ Add relevance scoring
8. ✅ Add member type filtering
9. ✅ Test search with various keywords

### Phase 3: WebSocket Integration
10. ✅ Add `search_api_docs` handler to WebSocketServer
11. ✅ Add `get_api_doc` handler to WebSocketServer
12. ✅ Add JSON-RPC method routing
13. ✅ Test via WebSocket client

### Phase 4: MCP Server Integration (Future)
14. ⏳ Create MCP tools in RevitMCP
15. ⏳ Map to RevitBridge WebSocket methods
16. ⏳ Add to MCP tool discovery
17. ⏳ Test via MCP client (Claude Code)

### Phase 5: Documentation & Testing
18. ✅ Update SPEC.md with new methods
19. ✅ Add version bump (1.2.0)
20. ✅ Create test cases in TestClient
21. ✅ Document usage examples

## Performance Considerations

### Initial Load
- RevitAPI.xml is ~15-20MB
- Contains ~50,000+ member entries
- Initial parse: 2-3 seconds estimated
- Cache in memory: ~100-150MB estimated

### Search Performance
- In-memory search on cached entries
- Expected: <100ms for typical searches
- Consider indexing if needed for better performance

### Memory Management
- Cache persists for Revit session lifetime
- Trade-off: memory for speed
- Acceptable given modern systems (16GB+ RAM typical)

## Error Handling

### Missing XML File
- Return error if RevitAPI.xml not found
- Provide clear message with expected path

### Parse Errors
- Log malformed XML entries
- Continue parsing remaining entries
- Don't fail entire operation for one bad entry

### Search Errors
- Empty results: return empty array, not error
- Invalid parameters: return JSON-RPC error

## Future Enhancements (Not in Initial Scope)

1. **Full-text search indexing** - Use Lucene.NET or similar for faster searches
2. **Related members** - Suggest related methods/types
3. **Code examples** - Parse and highlight code examples from `<example>` tags
4. **Type hierarchy** - Show inheritance chains and interfaces
5. **Cross-references** - Link to related types mentioned in documentation
6. **Search history** - Track frequently searched terms
7. **Multiple API files** - Support RevitAPIUI.xml, etc.

## Testing Strategy

### Unit Tests
- XML parsing correctness
- Search algorithm accuracy
- Member type filtering
- Result limiting

### Integration Tests
- WebSocket request/response
- Multi-version XML path resolution
- Cache initialization and reuse

### Manual Tests
- Search for common Revit API concepts
- Verify documentation accuracy
- Test edge cases (special characters, etc.)

## Documentation Updates Required

### SPEC.md
- Add new section: "API Documentation Search"
- Document both methods with examples
- Add to changelog (v1.2.0)

### README.md
- Add usage examples
- Explain benefits for MCP clients

## Success Criteria

1. ✅ Can search for "wall" and get all Wall-related methods
2. ✅ Can get exact documentation for `Wall.Create`
3. ✅ Works across Revit 2024, 2025, 2026
4. ✅ Search results include relevance scoring
5. ✅ Returns total match count even when limited
6. ✅ No performance degradation for other RevitBridge operations
7. ✅ MCP clients can discover and use the new tools

## Open Questions

1. **Q**: Should we cache the entire XML in memory or use lazy loading?
   **A**: Hybrid - parse entire XML on first search (2-3 sec), cache all entries

2. **Q**: How to handle method overloads in search results?
   **A**: Return all overloads, let caller filter by signature if needed

3. **Q**: Should search support regex patterns?
   **A**: Not in v1.2.0 - keep it simple with keyword matching

4. **Q**: What about RevitAPIUI.xml for UI-related types?
   **A**: Future enhancement - focus on RevitAPI.xml first
