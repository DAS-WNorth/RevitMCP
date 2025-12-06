using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace RevitMCP.Test;

public class TestClient
{
    public static async Task Main(string[] args)
    {
        Console.WriteLine("RevitMCP Test Client");
        Console.WriteLine("====================\n");

        var httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        var mcpUrl = "http://localhost:3000";

        try
        {
            // Test 1: Initialize
            Console.WriteLine("1. Sending initialize message...");
            var initMessage = new
            {
                jsonrpc = "2.0",
                id = 1,
                method = "initialize",
                @params = new
                {
                    protocolVersion = "2024-11-05",
                    capabilities = new { },
                    clientInfo = new
                    {
                        name = "test-client",
                        version = "1.0.0"
                    }
                }
            };

            var initJson = JsonSerializer.Serialize(initMessage);
            var initContent = new StringContent(initJson, Encoding.UTF8, "application/json");
            var initResponse = await httpClient.PostAsync(mcpUrl, initContent);
            var initResult = await initResponse.Content.ReadAsStringAsync();

            Console.WriteLine($"   Status: {initResponse.StatusCode}");
            Console.WriteLine($"   Response: {initResult}\n");

            await Task.Delay(500);

            // Test 2: List tools
            Console.WriteLine("2. Listing available tools...");
            var listMessage = new
            {
                jsonrpc = "2.0",
                id = 2,
                method = "tools/list",
                @params = new { }
            };

            var listJson = JsonSerializer.Serialize(listMessage);
            var listContent = new StringContent(listJson, Encoding.UTF8, "application/json");
            var listResponse = await httpClient.PostAsync(mcpUrl, listContent);
            var listResult = await listResponse.Content.ReadAsStringAsync();

            Console.WriteLine($"   Status: {listResponse.StatusCode}");

            // Pretty print the tools list
            var jsonDoc = JsonDocument.Parse(listResult);
            if (jsonDoc.RootElement.TryGetProperty("result", out var resultProp) &&
                resultProp.TryGetProperty("tools", out var toolsProp))
            {
                Console.WriteLine($"   Found {toolsProp.GetArrayLength()} tools:");
                foreach (var tool in toolsProp.EnumerateArray())
                {
                    if (tool.TryGetProperty("name", out var nameProp))
                    {
                        Console.WriteLine($"     - {nameProp.GetString()}");
                    }
                }
            }
            Console.WriteLine();

            await Task.Delay(500);

            // Test 3: Call get_status tool
            Console.WriteLine("3. Calling get_status tool...");
            var callMessage = new
            {
                jsonrpc = "2.0",
                id = 3,
                method = "tools/call",
                @params = new
                {
                    name = "get_status",
                    arguments = new { }
                }
            };

            var callJson = JsonSerializer.Serialize(callMessage);
            var callContent = new StringContent(callJson, Encoding.UTF8, "application/json");
            var callResponse = await httpClient.PostAsync(mcpUrl, callContent);
            var callResult = await callResponse.Content.ReadAsStringAsync();

            Console.WriteLine($"   Status: {callResponse.StatusCode}");
            Console.WriteLine($"   Response: {callResult}\n");

            Console.WriteLine("Test complete!");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"ERROR: {ex.Message}");
            Console.WriteLine(ex.StackTrace);
        }
    }
}
