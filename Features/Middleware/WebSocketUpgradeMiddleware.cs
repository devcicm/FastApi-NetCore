using System;
using System.IO;
using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using FastApi_NetCore.Core.Attributes;
using FastApi_NetCore.Core.Extensions;
using FastApi_NetCore.Core.Interfaces;
using FastApi_NetCore.Core.Interfaces.Streaming;
using FastApi_NetCore.Core.Streaming;
using FastApi_NetCore.Features.Routing;
using Microsoft.Extensions.Logging;

namespace FastApi_NetCore.Features.Middleware
{
    public class WebSocketUpgradeMiddleware : IMiddleware
    {
        private readonly ILoggerService _logger;
        private readonly IConnectionRegistry _connectionRegistry;
        private readonly WebSocketHandshake _handshake;
        private readonly HttpRouter _router;
        private readonly IServiceProvider _serviceProvider;

        public WebSocketUpgradeMiddleware(
            ILoggerService logger,
            IConnectionRegistry connectionRegistry,
            WebSocketHandshake handshake,
            HttpRouter router,
            IServiceProvider serviceProvider)
        {
            _logger = logger;
            _connectionRegistry = connectionRegistry;
            _handshake = handshake;
            _router = router;
            _serviceProvider = serviceProvider;
        }

        public async Task InvokeAsync(HttpListenerContext context, Func<Task> next)
        {
            var path = context.Request.Url?.AbsolutePath;
            _logger.LogDebug($"[WS-MIDDLEWARE] Invoke - Path: {path}, Method: {context.Request.HttpMethod}, IsWebSocketRequest: {context.Request.IsWebSocketRequest}");

            if (ShouldUpgradeToWebSocket(context))
            {
                _logger.LogInformation($"[WS-MIDDLEWARE] WebSocket upgrade request for path: {path}");

                try
                {
                    if (_router.TryGetStreamingRoute(path ?? "", out var routeInfo) && routeInfo.Value.StreamType == StreamingType.WebSocket)
                    {
                        var handlerType = routeInfo.Value.HandlerType;
                        var handler = _serviceProvider.GetService(handlerType) as BaseStreamingHandler;
                        var streamingOpts = routeInfo.Value.StreamingOptions;

                        if (handler != null)
                        {
                            await HandleWebSocketWithHandlerAsync(context, handler, streamingOpts);
                            return;
                        }
                        else
                        {
                            _logger.LogWarning($"[WS-MIDDLEWARE] Handler type {handlerType.Name} is not a BaseStreamingHandler, falling back to basic echo");
                        }
                    }

                    await HandleWebSocketBasicAsync(context);
                    return;
                }
                catch (Exception ex)
                {
                    _logger.LogError($"[WS-MIDDLEWARE] WebSocket acceptance failed: {ex.Message}");
                }
            }

            await next();
        }

        private bool ShouldUpgradeToWebSocket(HttpListenerContext context)
        {
            var request = context.Request;

            if (!request.HttpMethod.Equals("GET", StringComparison.OrdinalIgnoreCase))
                return false;

            if (request.IsWebSocketRequest)
            {
                _logger.LogDebug($"[WS-MIDDLEWARE] ShouldUpgrade check - Path: {request.Url?.AbsolutePath}, Method: {request.HttpMethod} - Detected as WebSocket request via IsWebSocketRequest");
                return true;
            }

            var upgradeHeader = request.Headers["Upgrade"];
            var connectionHeader = request.Headers["Connection"];
            var keyHeader = request.Headers["Sec-WebSocket-Key"];

            _logger.LogDebug($"[WS-MIDDLEWARE] ShouldUpgrade check - Path: {request.Url?.AbsolutePath}, Method: {request.HttpMethod}");
            _logger.LogDebug($"[WS-MIDDLEWARE] ShouldUpgrade check - IsWebSocketRequest: {request.IsWebSocketRequest}, Upgrade: '{upgradeHeader}', Connection: '{connectionHeader}', Sec-WebSocket-Key: '{(string.IsNullOrEmpty(keyHeader) ? "NULL/EMPTY" : keyHeader.Substring(0, Math.Min(10, keyHeader.Length)))}'");

            if (string.IsNullOrEmpty(upgradeHeader))
                return false;

            if (!upgradeHeader.Equals("websocket", StringComparison.OrdinalIgnoreCase))
                return false;

            if (string.IsNullOrEmpty(connectionHeader))
                return false;

            if (!connectionHeader.Contains("Upgrade", StringComparison.OrdinalIgnoreCase))
                return false;

            if (string.IsNullOrEmpty(keyHeader))
                return false;

            return true;
        }

        private async Task HandleWebSocketWithHandlerAsync(HttpListenerContext context, BaseStreamingHandler handler, StreamingOptionsAttribute? options)
        {
            if (!await _handshake.TryAcceptAsync(context))
            {
                _logger.LogWarning("[WS-MIDDLEWARE] WebSocket handshake failed");
                return;
            }

            var bufferSize = options?.BufferSize ?? 8192;
            var maxFrameSize = options?.MaxFrameSize ?? 65536;
            var enablePingPong = options?.EnablePingPong ?? true;
            var sendTimeout = options?.SendTimeoutSeconds ?? 30;

            _logger.LogInformation($"[WS-MIDDLEWARE] WebSocket options applied: BufferSize={bufferSize}, MaxFrameSize={maxFrameSize}, EnablePingPong={enablePingPong}");

            var connectionId = Guid.NewGuid().ToString();
            var protocolValidator = new WebSocketProtocolValidator(maxFrameSize);
            var frameHandler = new WebSocketFrameHandler(_logger, protocolValidator);

            var connection = new StreamingConnection(
                connectionId,
                StreamingType.WebSocket,
                context.Response.OutputStream,
                frameHandler,
                options,
                _logger);

            await _connectionRegistry.RegisterAsync(connection);

            _logger.LogInformation($"[WS-MIDDLEWARE] WebSocket connection established with handler: {connectionId}");

            try
            {
                handler.OnConnectedAsync(connection).ConfigureAwait(false);

                var receiveBuffer = new byte[bufferSize];

                while (connection.State == StreamingConnectionState.Connected)
                {
                    var frame = await frameHandler.ReadFrameAsync(context.Request.InputStream, CancellationToken.None);
                    if (frame == null) break;

                    await connection.HandleReceivedFrameAsync(frame.Value);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError($"[WS-MIDDLEWARE] Error in WebSocket handler loop: {ex.Message}");
                handler.OnErrorAsync(connection, ex);
            }
            finally
            {
                await _connectionRegistry.UnregisterAsync(connectionId, 1000);
                handler.OnDisconnectedAsync(connection, 1000);
                _logger.LogInformation($"[WS-MIDDLEWARE] WebSocket connection closed: {connectionId}");
            }
        }

        private async Task HandleWebSocketBasicAsync(HttpListenerContext context)
        {
            var wsContext = await context.AcceptWebSocketAsync(null);
            var webSocket = wsContext.WebSocket;
            var connectionId = Guid.NewGuid().ToString();

            _logger.LogInformation($"[WS-MIDDLEWARE] Basic WebSocket connection established: {connectionId}");

            var buffer = new byte[8192];
            var segment = new ArraySegment<byte>(buffer);

            try
            {
                while (webSocket.State == WebSocketState.Open)
                {
                    var result = await webSocket.ReceiveAsync(segment, CancellationToken.None);

                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        _logger.LogDebug($"[WS-MIDDLEWARE] Client sent close frame: {connectionId}");
                        break;
                    }

                    if (result.MessageType == WebSocketMessageType.Text || result.MessageType == WebSocketMessageType.Binary)
                    {
                        var message = Encoding.UTF8.GetString(buffer, 0, result.Count);
                        _logger.LogDebug($"[WS-MIDDLEWARE] Received from {connectionId}: {message}");

                        var echoResponse = Encoding.UTF8.GetBytes($"Echo: {message}");
                        await webSocket.SendAsync(
                            new ArraySegment<byte>(echoResponse),
                            WebSocketMessageType.Text,
                            true,
                            CancellationToken.None);
                    }
                }

                if (webSocket.State == WebSocketState.Open || webSocket.State == WebSocketState.CloseReceived)
                {
                    await webSocket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "Done", CancellationToken.None);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError($"[WS-MIDDLEWARE] Error in WebSocket loop: {ex.Message}");
            }
            finally
            {
                _logger.LogInformation($"[WS-MIDDLEWARE] WebSocket connection closed: {connectionId}");
            }
        }

        private string? GetTenantIdFromContext(HttpListenerContext context)
        {
            return context.GetItems().TryGetValue("TenantId", out var tenantId) ? tenantId as string : null;
        }
    }
}
