using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using RevitMCP.Models;

namespace RevitMCP.Services;

public class RevitBridgeClient : IDisposable
{
    private ClientWebSocket _webSocket;
    private readonly string _uri;
    private readonly ILogger<RevitBridgeClient> _logger;
    private int _requestId = 0;
    private bool _isConnected = false;
    private readonly SemaphoreSlim _connectionLock = new(1, 1);

    public RevitBridgeClient(ILogger<RevitBridgeClient> logger, IConfiguration configuration)
    {
        _logger = logger;
        _webSocket = new ClientWebSocket();

        var host = configuration["REVIT_BRIDGE_HOST"] ?? "127.0.0.1";
        var port = configuration["REVIT_BRIDGE_PORT"] ?? "27015";
        _uri = $"ws://{host}:{port}/";
    }

    public async Task<bool> ConnectAsync(CancellationToken cancellationToken = default)
    {
        await _connectionLock.WaitAsync(cancellationToken);
        try
        {
            if (_isConnected && _webSocket.State == WebSocketState.Open)
            {
                return true;
            }

            // If WebSocket is in an unusable state, create a new instance
            if (_webSocket.State != WebSocketState.None)
            {
                _logger.LogInformation("Disposing old WebSocket connection (state: {State})", _webSocket.State);
                _webSocket.Dispose();
                _webSocket = new ClientWebSocket();
            }

            _logger.LogInformation("Connecting to RevitBridge at {Uri}", _uri);
            await _webSocket.ConnectAsync(new Uri(_uri), cancellationToken);
            _isConnected = true;
            _logger.LogInformation("Connected to RevitBridge");
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to connect to RevitBridge at {Uri}", _uri);
            _isConnected = false;
            return false;
        }
        finally
        {
            _connectionLock.Release();
        }
    }

    public async Task<JsonRpcResponse> SendRequestAsync(string method, object? parameters = null, int timeoutMs = 30000, CancellationToken cancellationToken = default)
    {
        // Try to send the request, with automatic reconnection and retry on connection errors
        for (int attempt = 0; attempt < 2; attempt++)
        {
            // Ensure we're connected before attempting to send
            if (!_isConnected || _webSocket.State != WebSocketState.Open)
            {
                var connected = await ConnectAsync(cancellationToken);
                if (!connected)
                {
                    return new JsonRpcResponse
                    {
                        Error = new JsonRpcError
                        {
                            Code = -32000,
                            Message = "Cannot connect to RevitBridge. Ensure Revit is running and the RevitBridge plugin is loaded."
                        }
                    };
                }
            }

            var requestId = Interlocked.Increment(ref _requestId);
            var request = new JsonRpcRequest
            {
                Id = requestId,
                Method = method,
                Params = parameters
            };

            var requestJson = JsonSerializer.Serialize(request);
            _logger.LogDebug("Sending request {Id}: {Method} (attempt {Attempt})", requestId, method, attempt + 1);

            try
            {
                // Send the request
                var requestBytes = Encoding.UTF8.GetBytes(requestJson);
                await _webSocket.SendAsync(
                    new ArraySegment<byte>(requestBytes),
                    WebSocketMessageType.Text,
                    true,
                    cancellationToken);

                // Receive the response with timeout
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                cts.CancelAfter(timeoutMs);

                var buffer = new byte[1024 * 64]; // 64KB buffer
                var responseBuilder = new StringBuilder();

                while (true)
                {
                    var result = await _webSocket.ReceiveAsync(new ArraySegment<byte>(buffer), cts.Token);

                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        _isConnected = false;
                        _logger.LogWarning("WebSocket connection closed by server during request {Id}", requestId);

                        // If this was our first attempt, retry with reconnection
                        if (attempt == 0)
                        {
                            _logger.LogInformation("Retrying request after connection closed");
                            break; // Break out of while loop to retry
                        }

                        return new JsonRpcResponse
                        {
                            Error = new JsonRpcError
                            {
                                Code = -32000,
                                Message = "WebSocket connection closed"
                            }
                        };
                    }

                    responseBuilder.Append(Encoding.UTF8.GetString(buffer, 0, result.Count));

                    if (result.EndOfMessage)
                    {
                        break;
                    }
                }

                var responseJson = responseBuilder.ToString();

                // If we got here with an empty response, the connection was closed (break was called)
                if (string.IsNullOrEmpty(responseJson) && attempt == 0)
                {
                    continue; // Retry
                }

                _logger.LogDebug("Received response {Id}: {Response}", requestId, responseJson);

                var response = JsonSerializer.Deserialize<JsonRpcResponse>(responseJson);
                return response ?? new JsonRpcResponse
                {
                    Error = new JsonRpcError
                    {
                        Code = -32603,
                        Message = "Failed to deserialize response"
                    }
                };
            }
            catch (OperationCanceledException)
            {
                _logger.LogError("Request {Id} timed out after {Timeout}ms", requestId, timeoutMs);
                return new JsonRpcResponse
                {
                    Error = new JsonRpcError
                    {
                        Code = -32001,
                        Message = $"Operation timed out after {timeoutMs}ms"
                    }
                };
            }
            catch (WebSocketException ex) when (attempt == 0)
            {
                // WebSocket error on first attempt - mark disconnected and retry
                _logger.LogWarning(ex, "WebSocket error on request {Id}, retrying with reconnection", requestId);
                _isConnected = false;
                continue; // Retry
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error sending request {Id}", requestId);
                _isConnected = false;

                // If this was our first attempt, retry
                if (attempt == 0)
                {
                    _logger.LogInformation("Retrying request after error");
                    continue;
                }

                return new JsonRpcResponse
                {
                    Error = new JsonRpcError
                    {
                        Code = -32603,
                        Message = $"Internal error: {ex.Message}"
                    }
                };
            }
        }

        // Should never reach here, but just in case
        return new JsonRpcResponse
        {
            Error = new JsonRpcError
            {
                Code = -32603,
                Message = "Request failed after retry"
            }
        };
    }

    public async Task DisconnectAsync()
    {
        if (_webSocket.State == WebSocketState.Open)
        {
            _logger.LogInformation("Disconnecting from RevitBridge");
            await _webSocket.CloseAsync(WebSocketCloseStatus.NormalClosure, "Closing", CancellationToken.None);
            _isConnected = false;
        }
    }

    public void Dispose()
    {
        _webSocket?.Dispose();
        _connectionLock?.Dispose();
    }
}
