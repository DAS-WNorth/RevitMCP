using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Autodesk.Revit.UI;
using WatsonWebsocket;

namespace RevitBridge
{
    public class WebSocketServer
    {
        private WatsonWsServer _server;
        private readonly int _port;
        private readonly string _revitVersion;
        private readonly string _pluginVersion;
        private readonly CodeExecutionHandler _codeHandler;
        private readonly ExternalEvent _externalEvent;
        private readonly ElementQueryExternalHandler _queryHandler;
        private readonly ExternalEvent _queryExternalEvent;
        private readonly ScreenshotExternalHandler _screenshotHandler;
        private readonly ExternalEvent _screenshotExternalEvent;

        // JSON serializer options that include null values (required for JSON-RPC spec)
        private static readonly JsonSerializerOptions _jsonOptions = new JsonSerializerOptions
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.Never
        };

        public bool IsRunning => _server != null;

        public WebSocketServer(int port, string revitVersion, string pluginVersion,
                              CodeExecutionHandler codeHandler, ExternalEvent externalEvent,
                              ElementQueryExternalHandler queryHandler, ExternalEvent queryExternalEvent,
                              ScreenshotExternalHandler screenshotHandler, ExternalEvent screenshotExternalEvent)
        {
            _port = port;
            _revitVersion = revitVersion;
            _pluginVersion = pluginVersion;
            _codeHandler = codeHandler;
            _externalEvent = externalEvent;
            _queryHandler = queryHandler;
            _queryExternalEvent = queryExternalEvent;
            _screenshotHandler = screenshotHandler;
            _screenshotExternalEvent = screenshotExternalEvent;
        }

        public bool Start(out string errorMessage)
        {
            errorMessage = null;

            try
            {
                _server = new WatsonWsServer("127.0.0.1", _port, false);

                _server.ClientConnected += OnClientConnected;
                _server.ClientDisconnected += OnClientDisconnected;
                _server.MessageReceived += OnMessageReceived;

                _server.Start();

                return true;
            }
            catch (Exception ex)
            {
                errorMessage = $"Failed to start WebSocket server on port {_port}: {ex.Message}";
                _server = null;
                return false;
            }
        }

        public void Stop()
        {
            if (_server != null)
            {
                try
                {
                    _server.Stop();
                    _server.Dispose();
                }
                catch
                {
                    // Ignore errors during shutdown
                }
                finally
                {
                    _server = null;
                }
            }
        }

        private void OnClientConnected(object sender, ConnectionEventArgs args)
        {
            System.Diagnostics.Debug.WriteLine($"Client connected: {args.Client.IpPort}");
        }

        private void OnClientDisconnected(object sender, DisconnectionEventArgs args)
        {
            System.Diagnostics.Debug.WriteLine($"Client disconnected: {args.Client.IpPort}");
        }

        private void OnMessageReceived(object sender, MessageReceivedEventArgs args)
        {
            try
            {
                var message = Encoding.UTF8.GetString(args.Data.Array, args.Data.Offset, args.Data.Count);
                System.Diagnostics.Debug.WriteLine($"Received: {message}");

                var response = ProcessRequest(message);
                var responseBytes = Encoding.UTF8.GetBytes(response);

                _server.SendAsync(args.Client.Guid, responseBytes);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error processing message: {ex.Message}");

                // Send internal error response
                var errorResponse = new JsonRpcResponse
                {
                    jsonrpc = "2.0",
                    id = null,
                    error = new JsonRpcError
                    {
                        code = -32603,
                        message = "Internal error"
                    }
                };

                var responseBytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(errorResponse));
                _server.SendAsync(args.Client.Guid, responseBytes);
            }
        }

        private string ProcessRequest(string requestJson)
        {
            JsonRpcRequest request;

            try
            {
                request = JsonSerializer.Deserialize<JsonRpcRequest>(requestJson);
            }
            catch
            {
                // Parse error
                return JsonSerializer.Serialize(new JsonRpcResponse
                {
                    jsonrpc = "2.0",
                    id = null,
                    error = new JsonRpcError
                    {
                        code = -32700,
                        message = "Parse error"
                    }
                });
            }

            // Validate JSON-RPC version
            if (request.jsonrpc != "2.0")
            {
                return JsonSerializer.Serialize(new JsonRpcResponse
                {
                    jsonrpc = "2.0",
                    id = request.id,
                    error = new JsonRpcError
                    {
                        code = -32600,
                        message = "Invalid Request"
                    }
                });
            }

            // Route to command handler
            try
            {
                object result = request.method switch
                {
                    "get_status" => HandleGetStatus(),
                    "execute_code" => HandleExecuteCode(request),
                    "get_elements" => HandleGetElements(request),
                    "get_selected_elements" => HandleGetSelectedElements(request),
                    "take_screenshot" => HandleTakeScreenshot(request),
                    "search_api_docs" => HandleSearchApiDocs(request),
                    "get_api_doc" => HandleGetApiDoc(request),
                    _ => new JsonRpcError
                    {
                        code = -32601,
                        message = "Method not found"
                    }
                };

                // Check if result is an error
                if (result is JsonRpcError error)
                {
                    return JsonSerializer.Serialize(new JsonRpcResponse
                    {
                        jsonrpc = "2.0",
                        id = request.id,
                        error = error
                    });
                }

                // Success response
                return JsonSerializer.Serialize(new JsonRpcResponse
                {
                    jsonrpc = "2.0",
                    id = request.id,
                    result = result
                }, _jsonOptions);
            }
            catch (Exception ex)
            {
                return JsonSerializer.Serialize(new JsonRpcResponse
                {
                    jsonrpc = "2.0",
                    id = request.id,
                    error = new JsonRpcError
                    {
                        code = -32603,
                        message = $"Internal error: {ex.Message}"
                    }
                });
            }
        }

        private object HandleGetStatus()
        {
            return new StatusResult
            {
                revit_version = int.Parse(_revitVersion),
                plugin_version = _pluginVersion
            };
        }

        private object HandleExecuteCode(JsonRpcRequest request)
        {
            try
            {
                // Parse parameters
                var paramsElement = (JsonElement)request.@params;

                if (!paramsElement.TryGetProperty("code", out var codeElement))
                {
                    return new JsonRpcError
                    {
                        code = -32602,
                        message = "Invalid params: 'code' parameter is required"
                    };
                }

                string code = codeElement.GetString();
                int timeoutMs = 30000; // default

                if (paramsElement.TryGetProperty("timeout_ms", out var timeoutElement))
                {
                    timeoutMs = timeoutElement.GetInt32();
                    if (timeoutMs > 300000)
                    {
                        return new JsonRpcError
                        {
                            code = -32602,
                            message = "Invalid params: timeout_ms cannot exceed 300000"
                        };
                    }
                }

                // Execute code using ExternalEvent
                _codeHandler.ExecuteCode(code, timeoutMs);
                _externalEvent.Raise();
                _codeHandler.WaitForCompletion();

                var execResult = _codeHandler.GetResult();

                // Only return error if there's an actual error code (not transaction rollback)
                if (!execResult.Success && execResult.ErrorCode != 0)
                {
                    return new JsonRpcError
                    {
                        code = execResult.ErrorCode,
                        message = execResult.ErrorMessage
                    };
                }

                // Return result (including transaction rollback cases)
                return new ExecuteCodeResult
                {
                    success = execResult.Success,
                    output = execResult.Output ?? "",
                    return_value = execResult.ReturnValue,
                    execution_time_ms = execResult.ExecutionTimeMs,
                    failures = execResult.Failures,
                    transaction_rolled_back = execResult.TransactionRolledBack
                };
            }
            catch (Exception ex)
            {
                return new JsonRpcError
                {
                    code = -32603,
                    message = $"Internal error: {ex.Message}"
                };
            }
        }

        private object HandleGetElements(JsonRpcRequest request)
        {
            try
            {
                // Parse parameters
                var paramsElement = (JsonElement)request.@params;

                string category = null;
                string typeName = null;

                if (paramsElement.TryGetProperty("category", out var categoryElement))
                {
                    category = categoryElement.GetString();
                }

                if (paramsElement.TryGetProperty("type_name", out var typeNameElement))
                {
                    typeName = typeNameElement.GetString();
                }

                // Execute query using ExternalEvent
                _queryHandler.ExecuteQuery(category, typeName);
                _queryExternalEvent.Raise();
                _queryHandler.WaitForCompletion();

                ElementQueryResult queryResult;
                try
                {
                    queryResult = _queryHandler.GetResult();
                }
                catch (InvalidOperationException ex) when (ex.Message == "No active document")
                {
                    return new JsonRpcError
                    {
                        code = -32004,
                        message = "No active document: A Revit document must be open to query elements"
                    };
                }

                return queryResult;
            }
            catch (Exception ex)
            {
                return new JsonRpcError
                {
                    code = -32603,
                    message = $"Internal error: {ex.Message}"
                };
            }
        }

        private object HandleGetSelectedElements(JsonRpcRequest request)
        {
            try
            {
                // Execute query using ExternalEvent
                _queryHandler.ExecuteQuerySelected();
                _queryExternalEvent.Raise();
                _queryHandler.WaitForCompletion();

                ElementQueryResult queryResult;
                try
                {
                    queryResult = _queryHandler.GetResult();
                }
                catch (InvalidOperationException ex) when (ex.Message == "No active document")
                {
                    return new JsonRpcError
                    {
                        code = -32004,
                        message = "No active document: A Revit document must be open to query selected elements"
                    };
                }

                return queryResult;
            }
            catch (Exception ex)
            {
                return new JsonRpcError
                {
                    code = -32603,
                    message = $"Internal error: {ex.Message}"
                };
            }
        }

        private object HandleTakeScreenshot(JsonRpcRequest request)
        {
            try
            {
                // Parse parameters
                var paramsElement = (JsonElement)request.@params;

                string viewName = null;
                int? width = null;
                int? height = null;
                string format = null;
                string visualStyle = null;
                ViewControlParams viewControl = null;
                string outputPath = null;

                if (paramsElement.TryGetProperty("view_name", out var viewNameElement))
                {
                    viewName = viewNameElement.GetString();
                }

                if (paramsElement.TryGetProperty("width", out var widthElement))
                {
                    width = widthElement.GetInt32();
                }

                if (paramsElement.TryGetProperty("height", out var heightElement))
                {
                    height = heightElement.GetInt32();
                }

                if (paramsElement.TryGetProperty("format", out var formatElement))
                {
                    format = formatElement.GetString();
                }

                if (paramsElement.TryGetProperty("visual_style", out var visualStyleElement))
                {
                    visualStyle = visualStyleElement.GetString();
                }

                if (paramsElement.TryGetProperty("view_control", out var viewControlElement))
                {
                    viewControl = ParseViewControl(viewControlElement);
                }

                if (paramsElement.TryGetProperty("output_path", out var outputPathElement))
                {
                    outputPath = outputPathElement.GetString();
                }

                // Execute screenshot using ExternalEvent
                _screenshotHandler.ExecuteScreenshot(viewName, width, height, format, visualStyle, viewControl, outputPath);
                _screenshotExternalEvent.Raise();
                _screenshotHandler.WaitForCompletion();

                ScreenshotResult screenshotResult;
                try
                {
                    screenshotResult = _screenshotHandler.GetResult();
                }
                catch (InvalidOperationException ex) when (ex.Message == "No active document")
                {
                    return new JsonRpcError
                    {
                        code = -32004,
                        message = "No active document: A Revit document must be open to take screenshots"
                    };
                }

                if (!screenshotResult.Success)
                {
                    return new JsonRpcError
                    {
                        code = screenshotResult.ErrorCode,
                        message = screenshotResult.ErrorMessage
                    };
                }

                return screenshotResult;
            }
            catch (Exception ex)
            {
                return new JsonRpcError
                {
                    code = -32603,
                    message = $"Internal error: {ex.Message}"
                };
            }
        }

        private ViewControlParams ParseViewControl(JsonElement viewControlElement)
        {
            try
            {
                var eyePosElement = viewControlElement.GetProperty("eye_position");
                var targetPosElement = viewControlElement.GetProperty("target_position");

                var eyePosition = new Autodesk.Revit.DB.XYZ(
                    eyePosElement.GetProperty("x").GetDouble(),
                    eyePosElement.GetProperty("y").GetDouble(),
                    eyePosElement.GetProperty("z").GetDouble()
                );

                var targetPosition = new Autodesk.Revit.DB.XYZ(
                    targetPosElement.GetProperty("x").GetDouble(),
                    targetPosElement.GetProperty("y").GetDouble(),
                    targetPosElement.GetProperty("z").GetDouble()
                );

                Autodesk.Revit.DB.XYZ upDirection = null;
                if (viewControlElement.TryGetProperty("up_direction", out var upDirElement))
                {
                    upDirection = new Autodesk.Revit.DB.XYZ(
                        upDirElement.GetProperty("x").GetDouble(),
                        upDirElement.GetProperty("y").GetDouble(),
                        upDirElement.GetProperty("z").GetDouble()
                    );
                }

                return new ViewControlParams
                {
                    EyePosition = eyePosition,
                    TargetPosition = targetPosition,
                    UpDirection = upDirection
                };
            }
            catch
            {
                throw new ArgumentException("Invalid view_control parameters");
            }
        }

        private object HandleSearchApiDocs(JsonRpcRequest request)
        {
            try
            {
                var paramsElement = ((JsonElement)request.@params);

                // Extract parameters
                if (!paramsElement.TryGetProperty("keyword", out var keywordElement))
                {
                    return new JsonRpcError
                    {
                        code = -32602,
                        message = "Invalid params: 'keyword' parameter is required"
                    };
                }

                string keyword = keywordElement.GetString();

                // Optional member_types filter
                string[] memberTypes = null;
                if (paramsElement.TryGetProperty("member_types", out var memberTypesElement))
                {
                    var typesList = new List<string>();
                    foreach (var typeElement in memberTypesElement.EnumerateArray())
                    {
                        typesList.Add(typeElement.GetString());
                    }
                    memberTypes = typesList.ToArray();
                }

                // Optional limit
                int limit = 50; // default
                if (paramsElement.TryGetProperty("limit", out var limitElement))
                {
                    limit = limitElement.GetInt32();
                    if (limit < 1 || limit > 500)
                    {
                        return new JsonRpcError
                        {
                            code = -32602,
                            message = "Invalid params: limit must be between 1 and 500"
                        };
                    }
                }

                // Optional case_sensitive
                bool caseSensitive = false;
                if (paramsElement.TryGetProperty("case_sensitive", out var caseSensitiveElement))
                {
                    caseSensitive = caseSensitiveElement.GetBoolean();
                }

                // Perform search
                var result = ApiDocumentationCache.Search(keyword, memberTypes, limit, caseSensitive);
                return result;
            }
            catch (System.IO.FileNotFoundException ex)
            {
                return new JsonRpcError
                {
                    code = -32603,
                    message = $"RevitAPI.xml not found: {ex.Message}"
                };
            }
            catch (Exception ex)
            {
                return new JsonRpcError
                {
                    code = -32603,
                    message = $"Internal error: {ex.Message}"
                };
            }
        }

        private object HandleGetApiDoc(JsonRpcRequest request)
        {
            try
            {
                var paramsElement = ((JsonElement)request.@params);

                // Extract parameters
                if (!paramsElement.TryGetProperty("member_name", out var memberNameElement))
                {
                    return new JsonRpcError
                    {
                        code = -32602,
                        message = "Invalid params: 'member_name' parameter is required"
                    };
                }

                string memberName = memberNameElement.GetString();

                if (string.IsNullOrWhiteSpace(memberName))
                {
                    return new JsonRpcError
                    {
                        code = -32602,
                        message = "Invalid params: 'member_name' cannot be empty"
                    };
                }

                // Optional fuzzy_match
                bool fuzzyMatch = false;
                if (paramsElement.TryGetProperty("fuzzy_match", out var fuzzyMatchElement))
                {
                    fuzzyMatch = fuzzyMatchElement.GetBoolean();
                }

                // Get documentation
                var result = ApiDocumentationCache.GetDocumentation(memberName, fuzzyMatch);
                return result;
            }
            catch (System.IO.FileNotFoundException ex)
            {
                return new JsonRpcError
                {
                    code = -32603,
                    message = $"RevitAPI.xml not found: {ex.Message}"
                };
            }
            catch (Exception ex)
            {
                return new JsonRpcError
                {
                    code = -32603,
                    message = $"Internal error: {ex.Message}"
                };
            }
        }
    }

    // JSON-RPC 2.0 Classes
    public class JsonRpcRequest
    {
        public string jsonrpc { get; set; }
        public object id { get; set; }
        public string method { get; set; }
        public object @params { get; set; }
    }

    public class JsonRpcResponse
    {
        public string jsonrpc { get; set; }
        public object id { get; set; }

        public object result { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public JsonRpcError error { get; set; }
    }

    public class JsonRpcError
    {
        public int code { get; set; }
        public string message { get; set; }
    }

    public class StatusResult
    {
        public int revit_version { get; set; }
        public string plugin_version { get; set; }
    }

    public class ExecuteCodeResult
    {
        public bool success { get; set; }
        public string output { get; set; }
        public object return_value { get; set; }
        public long execution_time_ms { get; set; }
        public List<FailureInfo> failures { get; set; }
        public bool transaction_rolled_back { get; set; }
    }
}
