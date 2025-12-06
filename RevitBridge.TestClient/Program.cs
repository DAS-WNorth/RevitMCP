using System;
using System.Diagnostics;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace RevitBridge.TestClient
{
    class Program
    {
        private static ClientWebSocket _client = null!;
        private static int _requestId = 0;

        static async Task Main(string[] args)
        {
            Console.WriteLine("RevitBridge WebSocket Test Client");
            Console.WriteLine("===================================\n");

            // Parse command-line arguments
            if (args.Length == 0)
            {
                ShowUsage();
                return;
            }

            string testName = args[0].ToLower();

            using (_client = new ClientWebSocket())
            {
                var uri = new Uri("ws://127.0.0.1:27015");

                try
                {
                    Console.WriteLine($"Connecting to {uri}...");
                    await _client.ConnectAsync(uri, CancellationToken.None);
                    Console.WriteLine("Connected!\n");

                    // Run the specified test
                    bool testRan = await RunTest(testName);

                    if (!testRan)
                    {
                        Console.WriteLine($"Unknown test: {testName}");
                        ShowUsage();
                    }

                    // Close connection
                    await _client.CloseAsync(WebSocketCloseStatus.NormalClosure, "Closing", CancellationToken.None);
                    Console.WriteLine("\nConnection closed.");
                }
                catch (WebSocketException ex)
                {
                    Console.WriteLine($"\n❌ WebSocket Error: {ex.Message}");
                    Console.WriteLine("\nPossible causes:");
                    Console.WriteLine("  1. Revit is not running");
                    Console.WriteLine("  2. RevitBridge plugin is not loaded");
                    Console.WriteLine("  3. Port 27015 is blocked");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"\n❌ Error: {ex.Message}");
                }
            }
        }

        static void ShowUsage()
        {
            Console.WriteLine("Usage: dotnet run -- <test_name>");
            Console.WriteLine("\nAvailable tests:");
            Console.WriteLine("  get_status         - Get Revit and plugin version info");
            Console.WriteLine("  create_wall        - Create a wall using execute_code");
            Console.WriteLine("  overlapping_walls  - Create overlapping walls to test failure handling");
            Console.WriteLine("  query_all_walls    - Query all walls in the model");
            Console.WriteLine("  query_selected     - Query currently selected elements");
            Console.WriteLine("  take_screenshot    - Take a screenshot and open it");
            Console.WriteLine("  api_docs           - Test API documentation search");
            Console.WriteLine("  all                - Run all tests");
            Console.WriteLine("\nExample:");
            Console.WriteLine("  dotnet run -- overlapping_walls");
        }

        static async Task<bool> RunTest(string testName)
        {
            return testName switch
            {
                "get_status" => await TestGetStatus(),
                "create_wall" => await TestCreateWall(),
                "overlapping_walls" => await TestOverlappingWalls(),
                "query_all_walls" => await TestQueryAllWalls(),
                "query_selected" => await TestQuerySelected(),
                "take_screenshot" => await TestTakeScreenshot(),
                "api_docs" => await TestApiDocs(),
                "all" => await RunAllTests(),
                _ => false
            };
        }

        static async Task<bool> RunAllTests()
        {
            await TestGetStatus();
            Console.WriteLine();
            await TestCreateWall();
            Console.WriteLine();
            await TestOverlappingWalls();
            Console.WriteLine();
            await TestQueryAllWalls();
            Console.WriteLine();
            await TestQuerySelected();
            Console.WriteLine();
            await TestApiDocs();
            return true;
        }

        static async Task<bool> TestGetStatus()
        {
            Console.WriteLine("=== Test: get_status ===");

            var request = new
            {
                jsonrpc = "2.0",
                id = ++_requestId,
                method = "get_status",
                @params = new { }
            };

            var response = await SendRequest(request);

            using var doc = JsonDocument.Parse(response);
            var root = doc.RootElement;

            if (root.TryGetProperty("result", out var result))
            {
                Console.WriteLine("SUCCESS!");
                Console.WriteLine("--------");
                if (result.TryGetProperty("revit_version", out var version))
                    Console.WriteLine($"  Revit Version: {version.GetInt32()}");
                if (result.TryGetProperty("plugin_version", out var pluginVersion))
                    Console.WriteLine($"  Plugin Version: {pluginVersion.GetString()}");
            }
            else if (root.TryGetProperty("error", out var error))
            {
                PrintError(error);
            }

            return true;
        }

        static async Task<bool> TestCreateWall()
        {
            Console.WriteLine("=== Test: create_wall ===");

            var request = new
            {
                jsonrpc = "2.0",
                id = ++_requestId,
                method = "execute_code",
                @params = new
                {
                    code = @"using (Transaction trans = new Transaction(doc, ""Create Wall""))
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
    return $""Created wall with ID: {wall.Id}"";
}",
                    timeout_ms = 10000
                }
            };

            Console.WriteLine("Creating wall...");
            var response = await SendRequest(request);

            using var doc = JsonDocument.Parse(response);
            var root = doc.RootElement;

            if (root.TryGetProperty("result", out var result))
            {
                if (result.TryGetProperty("return_value", out var returnValue))
                {
                    Console.WriteLine($"✓ {returnValue.GetString()}");
                }
                if (result.TryGetProperty("execution_time_ms", out var execTime))
                {
                    Console.WriteLine($"  Execution time: {execTime.GetInt64()}ms");
                }
            }
            else if (root.TryGetProperty("error", out var error))
            {
                PrintError(error);
            }

            return true;
        }

        static async Task<bool> TestOverlappingWalls()
        {
            Console.WriteLine("=== Test: overlapping_walls ===");
            Console.WriteLine("This test creates two overlapping walls to trigger a warning.");
            Console.WriteLine();

            var request = new
            {
                jsonrpc = "2.0",
                id = ++_requestId,
                method = "execute_code",
                @params = new
                {
                    code = @"using (Transaction trans = new Transaction(doc, ""Create Overlapping Walls""))
{
    trans.Start();

    // Get the first level
    Level level = new FilteredElementCollector(doc)
        .OfClass(typeof(Level))
        .FirstElement() as Level;

    // Get a wall type
    WallType wallType = new FilteredElementCollector(doc)
        .OfClass(typeof(WallType))
        .FirstElement() as WallType;

    // Create same line for both walls (will cause overlap warning)
    Line line = Line.CreateBound(
        new XYZ(0, 0, 0),
        new XYZ(10, 0, 0)
    );

    // Create first wall
    Wall wall1 = Wall.Create(doc, line, level.Id, false);

    // Create second wall at SAME location (causes overlap warning)
    Wall wall2 = Wall.Create(doc, line, level.Id, false);

    trans.Commit();
    return $""Created overlapping walls: {wall1.Id} and {wall2.Id}"";
}",
                    timeout_ms = 15000
                }
            };

            Console.WriteLine("Creating overlapping walls...");
            var response = await SendRequest(request);

            using var doc = JsonDocument.Parse(response);
            var root = doc.RootElement;

            if (root.TryGetProperty("result", out var result))
            {
                Console.WriteLine("\n✓ Code executed");
                Console.WriteLine("================");

                if (result.TryGetProperty("success", out var success))
                {
                    Console.WriteLine($"Success: {success.GetBoolean()}");
                }

                if (result.TryGetProperty("transaction_rolled_back", out var rolledBack))
                {
                    bool wasRolledBack = rolledBack.GetBoolean();
                    Console.WriteLine($"Transaction Rolled Back: {wasRolledBack}");

                    if (wasRolledBack)
                    {
                        Console.WriteLine("⚠ Transaction was rolled back due to errors!");
                    }
                }

                if (result.TryGetProperty("return_value", out var returnValue))
                {
                    Console.WriteLine($"Return Value: {returnValue.GetString()}");
                }

                if (result.TryGetProperty("execution_time_ms", out var execTime))
                {
                    Console.WriteLine($"Execution Time: {execTime.GetInt64()}ms");
                }

                // Display failures
                if (result.TryGetProperty("failures", out var failures))
                {
                    Console.WriteLine("\n📋 FAILURES DETECTED:");
                    Console.WriteLine("====================");

                    int failureCount = 0;
                    foreach (var failure in failures.EnumerateArray())
                    {
                        failureCount++;
                        Console.WriteLine($"\nFailure #{failureCount}:");

                        if (failure.TryGetProperty("severity", out var severity))
                        {
                            string sev = severity.GetString() ?? "";
                            Console.WriteLine($"  Severity: {sev}");

                            if (sev == "Warning")
                                Console.Write("  ⚠ ");
                            else if (sev == "Error")
                                Console.Write("  ❌ ");
                        }

                        if (failure.TryGetProperty("description", out var description))
                        {
                            Console.WriteLine($"Description: {description.GetString()}");
                        }

                        if (failure.TryGetProperty("failure_definition_id", out var failureId))
                        {
                            Console.WriteLine($"  Failure ID: {failureId.GetString()}");
                        }

                        if (failure.TryGetProperty("failing_element_ids", out var failingIds))
                        {
                            var ids = failingIds.EnumerateArray().Select(id => id.GetInt32()).ToList();
                            if (ids.Count > 0)
                            {
                                Console.WriteLine($"  Failing Elements: [{string.Join(", ", ids)}]");
                            }
                        }

                        if (failure.TryGetProperty("additional_element_ids", out var additionalIds))
                        {
                            var ids = additionalIds.EnumerateArray().Select(id => id.GetInt32()).ToList();
                            if (ids.Count > 0)
                            {
                                Console.WriteLine($"  Additional Elements: [{string.Join(", ", ids)}]");
                            }
                        }
                    }

                    Console.WriteLine($"\nTotal failures: {failureCount}");
                }
                else
                {
                    Console.WriteLine("\n✓ No failures detected - transaction completed without warnings or errors");
                }
            }
            else if (root.TryGetProperty("error", out var error))
            {
                PrintError(error);
            }

            return true;
        }

        static async Task<bool> TestQueryAllWalls()
        {
            Console.WriteLine("=== Test: query_all_walls ===");

            var request = new
            {
                jsonrpc = "2.0",
                id = ++_requestId,
                method = "get_elements",
                @params = new
                {
                    category = "Walls"
                }
            };

            Console.WriteLine("Querying all walls...");
            var response = await SendRequest(request);

            using var doc = JsonDocument.Parse(response);
            var root = doc.RootElement;

            if (root.TryGetProperty("result", out var result))
            {
                Console.WriteLine("SUCCESS!");
                Console.WriteLine("--------");
                if (result.TryGetProperty("count", out var count))
                {
                    int elementCount = count.GetInt32();
                    Console.WriteLine($"  Found {elementCount} wall(s)\n");
                }
                if (result.TryGetProperty("elements", out var elements))
                {
                    foreach (var element in elements.EnumerateArray())
                    {
                        Console.WriteLine("  Element:");
                        if (element.TryGetProperty("id", out var id))
                            Console.WriteLine($"    ID: {id.GetInt32()}");
                        if (element.TryGetProperty("name", out var name))
                            Console.WriteLine($"    Name: {name.GetString()}");
                        if (element.TryGetProperty("type_name", out var typeName))
                            Console.WriteLine($"    Type: {typeName.GetString()}");
                        if (element.TryGetProperty("family_name", out var familyName))
                            Console.WriteLine($"    Family: {familyName.GetString()}");
                        if (element.TryGetProperty("location", out var location))
                        {
                            if (location.TryGetProperty("type", out var locType))
                            {
                                Console.WriteLine($"    Location Type: {locType.GetString()}");
                                if (locType.GetString() == "curve")
                                {
                                    if (location.TryGetProperty("start", out var start) &&
                                        location.TryGetProperty("end", out var end))
                                    {
                                        Console.WriteLine($"      Start: ({start.GetProperty("x").GetDouble():F2}, {start.GetProperty("y").GetDouble():F2}, {start.GetProperty("z").GetDouble():F2})");
                                        Console.WriteLine($"      End: ({end.GetProperty("x").GetDouble():F2}, {end.GetProperty("y").GetDouble():F2}, {end.GetProperty("z").GetDouble():F2})");
                                    }
                                }
                            }
                        }
                        Console.WriteLine();
                    }
                }
            }
            else if (root.TryGetProperty("error", out var error))
            {
                PrintError(error);
            }

            return true;
        }

        static async Task<bool> TestQuerySelected()
        {
            Console.WriteLine("=== Test: query_selected ===");

            var request = new
            {
                jsonrpc = "2.0",
                id = ++_requestId,
                method = "get_selected_elements",
                @params = new { }
            };

            Console.WriteLine("Querying selected elements...");
            var response = await SendRequest(request);

            using var doc = JsonDocument.Parse(response);
            var root = doc.RootElement;

            if (root.TryGetProperty("result", out var result))
            {
                Console.WriteLine("SUCCESS!");
                Console.WriteLine("--------");
                if (result.TryGetProperty("count", out var count))
                {
                    int elementCount = count.GetInt32();
                    Console.WriteLine($"  Found {elementCount} selected element(s)\n");

                    if (elementCount == 0)
                    {
                        Console.WriteLine("  No elements are currently selected in Revit.");
                    }
                }
                if (result.TryGetProperty("elements", out var elements))
                {
                    foreach (var element in elements.EnumerateArray())
                    {
                        Console.WriteLine("  Selected Element:");
                        if (element.TryGetProperty("id", out var id))
                            Console.WriteLine($"    ID: {id.GetInt32()}");
                        if (element.TryGetProperty("name", out var name))
                            Console.WriteLine($"    Name: {name.GetString()}");
                        if (element.TryGetProperty("category", out var category))
                            Console.WriteLine($"    Category: {category.GetString()}");
                        if (element.TryGetProperty("type_name", out var typeName))
                            Console.WriteLine($"    Type: {typeName.GetString()}");
                        if (element.TryGetProperty("family_name", out var familyName))
                            Console.WriteLine($"    Family: {familyName.GetString()}");
                        if (element.TryGetProperty("location", out var location))
                        {
                            if (location.TryGetProperty("type", out var locType))
                            {
                                Console.WriteLine($"    Location Type: {locType.GetString()}");
                                if (locType.GetString() == "curve")
                                {
                                    if (location.TryGetProperty("start", out var start) &&
                                        location.TryGetProperty("end", out var end))
                                    {
                                        Console.WriteLine($"      Start: ({start.GetProperty("x").GetDouble():F2}, {start.GetProperty("y").GetDouble():F2}, {start.GetProperty("z").GetDouble():F2})");
                                        Console.WriteLine($"      End: ({end.GetProperty("x").GetDouble():F2}, {end.GetProperty("y").GetDouble():F2}, {end.GetProperty("z").GetDouble():F2})");
                                    }
                                }
                                else if (locType.GetString() == "point")
                                {
                                    if (location.TryGetProperty("point", out var point))
                                    {
                                        Console.WriteLine($"      Point: ({point.GetProperty("x").GetDouble():F2}, {point.GetProperty("y").GetDouble():F2}, {point.GetProperty("z").GetDouble():F2})");
                                    }
                                }
                            }
                        }
                        Console.WriteLine();
                    }
                }
            }
            else if (root.TryGetProperty("error", out var error))
            {
                PrintError(error);
            }

            return true;
        }

        static async Task<bool> TestTakeScreenshot()
        {
            Console.WriteLine("=== Test: take_screenshot ===");

            // Create output path in temp directory with timestamp
            string fileName = $"revit_screenshot_{DateTime.Now:yyyyMMdd_HHmmss}.png";
            string outputPath = Path.Combine(Path.GetTempPath(), fileName);

            var request = new
            {
                jsonrpc = "2.0",
                id = ++_requestId,
                method = "take_screenshot",
                @params = new
                {
                    width = 1920,
                    format = "png",
                    visual_style = "realistic",
                    output_path = outputPath
                }
            };

            Console.WriteLine("Taking screenshot...");
            var response = await SendRequest(request);

            using var doc = JsonDocument.Parse(response);
            var root = doc.RootElement;

            if (root.TryGetProperty("result", out var result))
            {
                Console.WriteLine("SUCCESS!");
                Console.WriteLine("--------");

                if (result.TryGetProperty("file_path", out var filePath))
                {
                    string? path = filePath.GetString();
                    Console.WriteLine($"  File: {path}");

                    if (result.TryGetProperty("width", out var width))
                        Console.WriteLine($"  Width: {width.GetInt32()}px");
                    if (result.TryGetProperty("height", out var height))
                        Console.WriteLine($"  Height: {height.GetInt32()}px");
                    if (result.TryGetProperty("format", out var format))
                        Console.WriteLine($"  Format: {format.GetString()}");
                    if (result.TryGetProperty("visual_style_applied", out var styleApplied))
                    {
                        bool applied = styleApplied.GetBoolean();
                        Console.WriteLine($"  Visual Style Applied: {(applied ? "Yes" : "No")}");
                    }

                    // Auto-open the screenshot
                    if (!string.IsNullOrEmpty(path) && File.Exists(path))
                    {
                        Console.WriteLine("\n  Opening screenshot...");
                        try
                        {
                            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine($"  Warning: Could not open file: {ex.Message}");
                        }
                    }
                }
            }
            else if (root.TryGetProperty("error", out var error))
            {
                PrintError(error);
            }

            return true;
        }

        static async Task<string> SendRequest(object request)
        {
            string requestJson = JsonSerializer.Serialize(request);
            var requestBytes = Encoding.UTF8.GetBytes(requestJson);
            await _client.SendAsync(
                new ArraySegment<byte>(requestBytes),
                WebSocketMessageType.Text,
                true,
                CancellationToken.None);

            // Use larger buffer and accumulate data until EndOfMessage
            var buffer = new byte[65536]; // 64KB buffer
            var messageBytes = new List<byte>();
            WebSocketReceiveResult result;

            do
            {
                result = await _client.ReceiveAsync(
                    new ArraySegment<byte>(buffer),
                    CancellationToken.None);

                messageBytes.AddRange(new ArraySegment<byte>(buffer, 0, result.Count));
            } while (!result.EndOfMessage);

            return Encoding.UTF8.GetString(messageBytes.ToArray());
        }

        static async Task<bool> TestApiDocs()
        {
            Console.WriteLine("=== Test: API Documentation Search ===");
            Console.WriteLine("This test exercises all API documentation search features.\n");

            int passed = 0;
            int total = 0;

            // Test 1: Basic keyword search
            total++;
            Console.WriteLine($"[Test {total}] Search for 'wall create' (basic keyword search)");
            var request1 = new
            {
                jsonrpc = "2.0",
                id = ++_requestId,
                method = "search_api_docs",
                @params = new
                {
                    keyword = "wall create"
                }
            };

            var response1 = await SendRequest(request1);
            using (var doc1 = JsonDocument.Parse(response1))
            {
                var root1 = doc1.RootElement;
                if (root1.TryGetProperty("result", out var result1))
                {
                    var totalMatches = result1.GetProperty("total_matches").GetInt32();
                    var returnedCount = result1.GetProperty("returned_count").GetInt32();
                    Console.WriteLine($"  ✓ Found {totalMatches} matches, returned {returnedCount}");
                    if (totalMatches > 0) passed++;
                }
                else
                {
                    Console.WriteLine("  ✗ FAILED - No result returned");
                    PrintError(root1.GetProperty("error"));
                }
            }
            Console.WriteLine();

            // Test 2: Search with member type filter
            total++;
            Console.WriteLine($"[Test {total}] Search for 'create' filtered to Methods only");
            var request2 = new
            {
                jsonrpc = "2.0",
                id = ++_requestId,
                method = "search_api_docs",
                @params = new
                {
                    keyword = "create",
                    member_types = new[] { "Method" },
                    limit = 5
                }
            };

            var response2 = await SendRequest(request2);
            using (var doc2 = JsonDocument.Parse(response2))
            {
                var root2 = doc2.RootElement;
                if (root2.TryGetProperty("result", out var result2))
                {
                    var results = result2.GetProperty("results");
                    var count = results.GetArrayLength();
                    Console.WriteLine($"  ✓ Returned {count} results (limited to 5)");

                    // Verify all are Methods
                    bool allMethods = true;
                    foreach (var item in results.EnumerateArray())
                    {
                        var memberType = item.GetProperty("member_type").GetString();
                        if (memberType != "Method")
                        {
                            allMethods = false;
                            Console.WriteLine($"  ✗ Found non-Method: {memberType}");
                        }
                    }
                    if (allMethods)
                    {
                        Console.WriteLine("  ✓ All results are Methods");
                        passed++;
                    }
                }
                else
                {
                    Console.WriteLine("  ✗ FAILED");
                    PrintError(root2.GetProperty("error"));
                }
            }
            Console.WriteLine();

            // Test 3: Search with custom limit
            total++;
            Console.WriteLine($"[Test {total}] Search for 'element' with limit=3");
            var request3 = new
            {
                jsonrpc = "2.0",
                id = ++_requestId,
                method = "search_api_docs",
                @params = new
                {
                    keyword = "element",
                    limit = 3
                }
            };

            var response3 = await SendRequest(request3);
            using (var doc3 = JsonDocument.Parse(response3))
            {
                var root3 = doc3.RootElement;
                if (root3.TryGetProperty("result", out var result3))
                {
                    var returned = result3.GetProperty("returned_count").GetInt32();
                    var total_matches = result3.GetProperty("total_matches").GetInt32();
                    var truncated = result3.GetProperty("truncated").GetBoolean();

                    Console.WriteLine($"  ✓ Total matches: {total_matches}");
                    Console.WriteLine($"  ✓ Returned: {returned}");
                    Console.WriteLine($"  ✓ Truncated: {truncated}");

                    if (returned == 3 && truncated == true)
                    {
                        Console.WriteLine("  ✓ Limit correctly applied");
                        passed++;
                    }
                    else
                    {
                        Console.WriteLine("  ✗ Limit not correctly applied");
                    }
                }
                else
                {
                    Console.WriteLine("  ✗ FAILED");
                    PrintError(root3.GetProperty("error"));
                }
            }
            Console.WriteLine();

            // Test 4: Search that returns no results
            total++;
            Console.WriteLine($"[Test {total}] Search for 'xyzabc123nonexistent' (should return nothing)");
            var request4 = new
            {
                jsonrpc = "2.0",
                id = ++_requestId,
                method = "search_api_docs",
                @params = new
                {
                    keyword = "xyzabc123nonexistent"
                }
            };

            var response4 = await SendRequest(request4);
            using (var doc4 = JsonDocument.Parse(response4))
            {
                var root4 = doc4.RootElement;
                if (root4.TryGetProperty("result", out var result4))
                {
                    var totalMatches = result4.GetProperty("total_matches").GetInt32();
                    var returnedCount = result4.GetProperty("returned_count").GetInt32();

                    if (totalMatches == 0 && returnedCount == 0)
                    {
                        Console.WriteLine("  ✓ Correctly returned no results");
                        passed++;
                    }
                    else
                    {
                        Console.WriteLine($"  ✗ Expected 0 results, got {totalMatches}");
                    }
                }
                else
                {
                    Console.WriteLine("  ✗ FAILED");
                    PrintError(root4.GetProperty("error"));
                }
            }
            Console.WriteLine();

            // Test 5: Case-sensitive search
            total++;
            Console.WriteLine($"[Test {total}] Search for 'Wall' (case-sensitive)");
            var request5 = new
            {
                jsonrpc = "2.0",
                id = ++_requestId,
                method = "search_api_docs",
                @params = new
                {
                    keyword = "Wall",
                    case_sensitive = true,
                    limit = 10
                }
            };

            var response5 = await SendRequest(request5);
            using (var doc5 = JsonDocument.Parse(response5))
            {
                var root5 = doc5.RootElement;
                if (root5.TryGetProperty("result", out var result5))
                {
                    var matches = result5.GetProperty("total_matches").GetInt32();
                    Console.WriteLine($"  ✓ Found {matches} case-sensitive matches");
                    if (matches > 0) passed++;
                }
                else
                {
                    Console.WriteLine("  ✗ FAILED");
                    PrintError(root5.GetProperty("error"));
                }
            }
            Console.WriteLine();

            // Test 6: Get API doc - exact match
            total++;
            Console.WriteLine($"[Test {total}] Get documentation for 'Autodesk.Revit.DB.Wall' (exact match)");
            var request6 = new
            {
                jsonrpc = "2.0",
                id = ++_requestId,
                method = "get_api_doc",
                @params = new
                {
                    member_name = "Autodesk.Revit.DB.Wall"
                }
            };

            var response6 = await SendRequest(request6);
            using (var doc6 = JsonDocument.Parse(response6))
            {
                var root6 = doc6.RootElement;
                if (root6.TryGetProperty("result", out var result6) && result6.ValueKind != JsonValueKind.Null)
                {
                    var memberName = result6.GetProperty("member_name").GetString();
                    var memberType = result6.GetProperty("member_type").GetString();
                    var summary = result6.TryGetProperty("summary", out var summaryProp) ? summaryProp.GetString() : null;

                    Console.WriteLine($"  ✓ Found: {memberName}");
                    Console.WriteLine($"  ✓ Type: {memberType}");
                    if (!string.IsNullOrEmpty(summary))
                    {
                        Console.WriteLine($"  ✓ Summary: {summary.Substring(0, Math.Min(80, summary.Length))}...");
                    }
                    passed++;
                }
                else
                {
                    Console.WriteLine("  ✗ FAILED - No documentation found");
                }
            }
            Console.WriteLine();

            // Test 7: Get API doc - fuzzy match
            total++;
            Console.WriteLine($"[Test {total}] Get documentation for 'Wall.Create' (fuzzy match)");
            var request7 = new
            {
                jsonrpc = "2.0",
                id = ++_requestId,
                method = "get_api_doc",
                @params = new
                {
                    member_name = "Wall.Create",
                    fuzzy_match = true
                }
            };

            var response7 = await SendRequest(request7);
            using (var doc7 = JsonDocument.Parse(response7))
            {
                var root7 = doc7.RootElement;
                if (root7.TryGetProperty("result", out var result7) && result7.ValueKind != JsonValueKind.Null)
                {
                    if (result7.ValueKind == JsonValueKind.Array)
                    {
                        var count = result7.GetArrayLength();
                        Console.WriteLine($"  ✓ Found {count} fuzzy matches");

                        // Show first few matches
                        int shown = 0;
                        foreach (var match in result7.EnumerateArray())
                        {
                            if (shown++ >= 3) break;
                            var name = match.GetProperty("member_name").GetString();
                            Console.WriteLine($"    - {name}");
                        }
                        passed++;
                    }
                    else
                    {
                        // Single exact match
                        var memberName = result7.GetProperty("member_name").GetString();
                        Console.WriteLine($"  ✓ Found exact match: {memberName}");
                        passed++;
                    }
                }
                else
                {
                    Console.WriteLine("  ✗ FAILED - No matches found");
                }
            }
            Console.WriteLine();

            // Test 8: Get API doc - nonexistent
            total++;
            Console.WriteLine($"[Test {total}] Get documentation for 'NonExistentClass123' (should be null)");
            var request8 = new
            {
                jsonrpc = "2.0",
                id = ++_requestId,
                method = "get_api_doc",
                @params = new
                {
                    member_name = "NonExistentClass123"
                }
            };

            var response8 = await SendRequest(request8);
            using (var doc8 = JsonDocument.Parse(response8))
            {
                var root8 = doc8.RootElement;
                if (root8.TryGetProperty("result", out var result8) && result8.ValueKind == JsonValueKind.Null)
                {
                    Console.WriteLine("  ✓ Correctly returned null for nonexistent member");
                    passed++;
                }
                else
                {
                    Console.WriteLine("  ✗ FAILED - Should have returned null");
                }
            }
            Console.WriteLine();

            // Summary
            Console.WriteLine("======================");
            Console.WriteLine($"Test Results: {passed}/{total} passed");
            Console.WriteLine("======================");

            return true;
        }

        static void PrintError(JsonElement error)
        {
            Console.WriteLine("ERROR!");
            Console.WriteLine("------");
            if (error.TryGetProperty("code", out var code))
            {
                Console.WriteLine($"  Code: {code.GetInt32()}");
            }
            if (error.TryGetProperty("message", out var message))
            {
                Console.WriteLine($"  Message: {message.GetString()}");
            }
        }
    }
}
