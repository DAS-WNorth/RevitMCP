using System.ComponentModel;
using System.Text.Json;
using ModelContextProtocol.Server;
using RevitMCP.Services;

namespace RevitMCP.Tools;

// View control parameters for screenshot camera positioning
public class ViewControlParams
{
    public required PositionParams eye_position { get; set; }
    public required PositionParams target_position { get; set; }
    public PositionParams? up_direction { get; set; }
}

public class PositionParams
{
    public double x { get; set; }
    public double y { get; set; }
    public double z { get; set; }
}

[McpServerToolType]
public class RevitTools
{
    private readonly RevitBridgeClient _revitBridge;
    private readonly ILogger<RevitTools> _logger;

    public RevitTools(RevitBridgeClient revitBridge, ILogger<RevitTools> logger)
    {
        _revitBridge = revitBridge;
        _logger = logger;
    }

    [McpServerTool]
    [Description("Get the status of the Revit connection and application information including Revit version and plugin version")]
    public async Task<object> GetStatusAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Handling get_status request");

        try
        {
            var response = await _revitBridge.SendRequestAsync("get_status", null, 10000, cancellationToken);

            if (response.Error != null)
            {
                _logger.LogWarning("get_status failed: Code {Code}, Message: {Message}", response.Error.Code, response.Error.Message);
                return new
                {
                    success = false,
                    error_code = response.Error.Code,
                    error_message = response.Error.Message
                };
            }

            return response.Result ?? new { error = "No result returned" };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting Revit status");
            throw;
        }
    }

    [McpServerTool]
    [Description("Execute C# code in the Revit context with access to the Revit API. Available variables: doc (Document), uiapp (UIApplication), app (Application).")]
    public async Task<object> ExecuteCodeAsync(
        [Description("C# code to execute. You have access to: doc (current Document), uiapp (UIApplication), app (Application). Use 'return' to return a value.")]
        string code,
        [Description("Execution timeout in milliseconds")]
        int timeout_ms = 10000,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            throw new ArgumentException("Code parameter cannot be empty", nameof(code));
        }

        _logger.LogInformation("Executing code with timeout {TimeoutMs}ms", timeout_ms);

        try
        {
            var parameters = new
            {
                code = code,
                timeout_ms = timeout_ms
            };

            // Add 5s buffer to timeout for communication overhead
            var response = await _revitBridge.SendRequestAsync("execute_code", parameters, timeout_ms + 5000, cancellationToken);

            if (response.Error != null)
            {
                _logger.LogWarning("Code execution failed: Code {Code}, Message: {Message}", response.Error.Code, response.Error.Message);
                return new
                {
                    success = false,
                    error_code = response.Error.Code,
                    error_message = response.Error.Message
                };
            }

            _logger.LogInformation("Code executed successfully");
            return response.Result ?? new { error = "No result returned" };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error executing code");
            throw;
        }
    }

    [McpServerTool]
    [Description("Query elements in the active Revit document by category and/or type name")]
    public async Task<object> GetElementsAsync(
        [Description("Filter by Revit category name (e.g., 'Walls', 'Doors', 'Windows'). Optional.")]
        string? category = null,
        [Description("Filter by type or family name with wildcard support (* for any characters, ? for single character). Optional.")]
        string? type_name = null,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Querying elements with category={Category}, type_name={TypeName}", category, type_name);

        try
        {
            var parameters = new Dictionary<string, object?>();
            if (category != null) parameters["category"] = category;
            if (type_name != null) parameters["type_name"] = type_name;

            var response = await _revitBridge.SendRequestAsync(
                "get_elements",
                parameters.Count > 0 ? parameters : null,
                30000,
                cancellationToken);

            if (response.Error != null)
            {
                _logger.LogWarning("Element query failed: Code {Code}, Message: {Message}", response.Error.Code, response.Error.Message);
                return new
                {
                    success = false,
                    error_code = response.Error.Code,
                    error_message = response.Error.Message
                };
            }

            _logger.LogInformation("Element query completed successfully");
            return response.Result ?? new { count = 0, elements = Array.Empty<object>() };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error querying elements");
            throw;
        }
    }

    [McpServerTool]
    [Description("Query elements that are currently selected in Revit")]
    public async Task<object> GetSelectedElementsAsync(
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Querying selected elements");

        try
        {
            var response = await _revitBridge.SendRequestAsync(
                "get_selected_elements",
                null,  // No parameters
                30000,
                cancellationToken);

            if (response.Error != null)
            {
                _logger.LogWarning("Selected elements query failed: Code {Code}, Message: {Message}", response.Error.Code, response.Error.Message);
                return new
                {
                    success = false,
                    error_code = response.Error.Code,
                    error_message = response.Error.Message
                };
            }

            _logger.LogInformation("Selected elements query completed successfully");
            return response.Result ?? new { count = 0, elements = Array.Empty<object>() };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error querying selected elements");
            throw;
        }
    }

    [McpServerTool]
    [Description("Capture a screenshot of a Revit view with optional camera control and visual styling")]
    public async Task<object> TakeScreenshotAsync(
        [Description("Name of specific view to capture. If omitted, captures active view")]
        string? view_name = null,
        [Description("Width in pixels. If omitted, uses current viewport size")]
        int? width = null,
        [Description("Height in pixels. If omitted, uses current viewport size")]
        int? height = null,
        [Description("Image format: 'png', 'jpg', or 'bmp'. Default: 'png'")]
        string? format = null,
        [Description("Visual style: 'wireframe', 'hidden_line', 'shaded', 'consistent_colors', 'realistic', 'ray_trace'")]
        string? visual_style = null,
        [Description("Camera position and orientation with eye_position, target_position, and optional up_direction")]
        ViewControlParams? view_control = null,
        [Description("Absolute file path to save screenshot. If omitted, returns base64-encoded image data")]
        string? output_path = null,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Taking screenshot with view_name={ViewName}, size={Width}x{Height}", view_name, width, height);

        try
        {
            var parameters = new Dictionary<string, object?>();
            if (view_name != null) parameters["view_name"] = view_name;
            if (width != null) parameters["width"] = width;
            if (height != null) parameters["height"] = height;
            if (format != null) parameters["format"] = format;
            if (visual_style != null) parameters["visual_style"] = visual_style;
            if (view_control != null) parameters["view_control"] = view_control;
            if (output_path != null) parameters["output_path"] = output_path;

            var response = await _revitBridge.SendRequestAsync(
                "take_screenshot",
                parameters.Count > 0 ? parameters : null,
                60000,  // 60 second timeout for screenshot operations
                cancellationToken);

            if (response.Error != null)
            {
                _logger.LogWarning("Screenshot failed: Code {Code}, Message: {Message}", response.Error.Code, response.Error.Message);
                return new
                {
                    success = false,
                    error_code = response.Error.Code,
                    error_message = response.Error.Message
                };
            }

            _logger.LogInformation("Screenshot completed successfully");
            return response.Result ?? new { success = false, error = "No result returned" };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error taking screenshot");
            throw;
        }
    }

    [McpServerTool]
    [Description("Search the Revit API documentation by keyword. Returns matching types, methods, properties, and other API members with relevance scoring. Use this to discover available Revit API functionality, find methods to accomplish tasks, or understand API structure. Results include summaries, parameters, return types, and examples where available.")]
    public async Task<object> SearchApiDocsAsync(
        [Description("Search term or phrase to find in API documentation")]
        string keyword,
        [Description("Optional array of member types to filter: Method, Property, Type, Field, Enum")]
        string[]? member_types = null,
        [Description("Maximum number of results to return (default: 50, max: 500)")]
        int? limit = null,
        [Description("Whether search should be case-sensitive (default: false)")]
        bool? case_sensitive = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(keyword))
        {
            throw new ArgumentException("Keyword parameter cannot be empty", nameof(keyword));
        }

        _logger.LogInformation("Searching API docs with keyword={Keyword}, limit={Limit}", keyword, limit);

        try
        {
            var parameters = new Dictionary<string, object?>();
            parameters["keyword"] = keyword;
            if (member_types != null) parameters["member_types"] = member_types;
            if (limit != null) parameters["limit"] = limit;
            if (case_sensitive != null) parameters["case_sensitive"] = case_sensitive;

            // First search may take 2-3 seconds to load XML, subsequent searches are fast
            var response = await _revitBridge.SendRequestAsync(
                "search_api_docs",
                parameters,
                10000,  // 10 second timeout for first search
                cancellationToken);

            if (response.Error != null)
            {
                _logger.LogWarning("API docs search failed: Code {Code}, Message: {Message}", response.Error.Code, response.Error.Message);
                return new
                {
                    success = false,
                    error_code = response.Error.Code,
                    error_message = response.Error.Message
                };
            }

            _logger.LogInformation("API docs search completed successfully");
            return response.Result ?? new { results = Array.Empty<object>(), total_matches = 0, returned_count = 0, truncated = false };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error searching API docs");
            throw;
        }
    }

    [McpServerTool]
    [Description("Get detailed documentation for a specific Revit API member by name. Use exact fully-qualified names (e.g., 'Autodesk.Revit.DB.Wall.Create') or enable fuzzy_match to find partial matches. Returns comprehensive documentation including summary, parameters, return type, exceptions, remarks, and examples. Returns null if member is not found.")]
    public async Task<object> GetApiDocAsync(
        [Description("Fully qualified member name (e.g., 'Autodesk.Revit.DB.Wall.Create')")]
        string member_name,
        [Description("Enable fuzzy matching to find partial matches (default: false)")]
        bool? fuzzy_match = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(member_name))
        {
            throw new ArgumentException("Member name parameter cannot be empty", nameof(member_name));
        }

        _logger.LogInformation("Getting API doc for member_name={MemberName}, fuzzy_match={FuzzyMatch}", member_name, fuzzy_match);

        try
        {
            var parameters = new Dictionary<string, object?>();
            parameters["member_name"] = member_name;
            if (fuzzy_match != null) parameters["fuzzy_match"] = fuzzy_match;

            var response = await _revitBridge.SendRequestAsync(
                "get_api_doc",
                parameters,
                10000,  // 10 second timeout
                cancellationToken);

            if (response.Error != null)
            {
                _logger.LogWarning("Get API doc failed: Code {Code}, Message: {Message}", response.Error.Code, response.Error.Message);
                return new
                {
                    success = false,
                    error_code = response.Error.Code,
                    error_message = response.Error.Message
                };
            }

            _logger.LogInformation("Get API doc completed successfully");
            // Result can be null (not found), a single object, or an array - return as is
            return response.Result ?? new { };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting API doc");
            throw;
        }
    }
}
