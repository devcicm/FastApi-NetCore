using System;
using System.Net;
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
    public class StreamingConnectionMiddleware : IMiddleware
    {
        private readonly ILoggerService _logger;
        private readonly IConnectionRegistry _connectionRegistry;
        private readonly SseConnectionHandler _sseHandler;
        private readonly HttpRouter _router;
        private readonly IServiceProvider _serviceProvider;

        public StreamingConnectionMiddleware(
            ILoggerService logger,
            IConnectionRegistry connectionRegistry,
            SseConnectionHandler sseHandler,
            HttpRouter router,
            IServiceProvider serviceProvider)
        {
            _logger = logger;
            _connectionRegistry = connectionRegistry;
            _sseHandler = sseHandler;
            _router = router;
            _serviceProvider = serviceProvider;
        }

        public async Task InvokeAsync(HttpListenerContext context, Func<Task> next)
        {
            var path = context.Request.Url?.AbsolutePath ?? "";

            if (ShouldEstablishSse(context, path))
            {
                _logger.LogInformation($"[SSE-MIDDLEWARE] SSE connection request for path: {path}");

                try
                {
                    if (_router.TryGetStreamingRoute(path, out var routeInfo) && routeInfo.Value.StreamType == StreamingType.ServerSentEvents)
                    {
                        var handlerType = routeInfo.Value.HandlerType;
                        var handler = _serviceProvider.GetService(handlerType) as BaseStreamingHandler;
                        var streamingOpts = routeInfo.Value.StreamingOptions;

                        if (handler != null)
                        {
                            await HandleSseWithHandlerAsync(context, handler, streamingOpts);
                            return;
                        }
                    }

                    await HandleSseBasicAsync(context);
                    return;
                }
                catch (Exception ex)
                {
                    _logger.LogError($"[SSE-MIDDLEWARE] SSE connection error: {ex.Message}");
                }

                return;
            }

            await next();
        }

        private bool ShouldEstablishSse(HttpListenerContext context, string path)
        {
            var request = context.Request;

            if (!request.HttpMethod.Equals("GET", StringComparison.OrdinalIgnoreCase))
                return false;

            var acceptHeader = request.Headers["Accept"];
            if (string.IsNullOrEmpty(acceptHeader))
                return false;

            if (acceptHeader.Contains("text/event-stream", StringComparison.OrdinalIgnoreCase))
                return true;

            if (path.Contains("/sse/", StringComparison.OrdinalIgnoreCase) ||
                path.Contains("/events/", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return false;
        }

        private async Task HandleSseWithHandlerAsync(HttpListenerContext context, BaseStreamingHandler handler, StreamingOptionsAttribute? options)
        {
            var keepAliveInterval = options?.KeepAliveIntervalSeconds ?? 30;

            _logger.LogInformation($"[SSE-MIDDLEWARE] SSE options applied: KeepAliveInterval={keepAliveInterval}s");

            var connection = await _sseHandler.EstablishConnectionAsync(context, options);

            var tenantId = GetTenantIdFromContext(context);
            connection.TenantId = tenantId;

            await _connectionRegistry.RegisterAsync(connection);

            _logger.LogInformation($"[SSE-MIDDLEWARE] SSE connection established with handler: {connection.ConnectionId}");

            connection.SetConnected();
            await handler.OnConnectedAsync(connection);

            connection.OnClose += async (conn) =>
            {
                await handler.OnDisconnectedAsync(conn, 1000);
            };

            var clientCloseTask = WaitForClientCloseAsync(context, connection, keepAliveInterval);

            try
            {
                await clientCloseTask;
            }
            finally
            {
                await _connectionRegistry.UnregisterAsync(connection.ConnectionId, 1000);
                _logger.LogInformation($"[SSE-MIDDLEWARE] SSE connection closed: {connection.ConnectionId}");
            }
        }

        private async Task HandleSseBasicAsync(HttpListenerContext context)
        {
            var connection = await _sseHandler.EstablishConnectionAsync(context);

            var tenantId = GetTenantIdFromContext(context);
            connection.TenantId = tenantId;

            await _connectionRegistry.RegisterAsync(connection);

            _logger.LogInformation($"[SSE-MIDDLEWARE] SSE connection established: {connection.ConnectionId} for tenant: {tenantId ?? "unknown"}");

            connection.SetConnected();

            var keepAliveTask = StartKeepAliveLoopAsync(connection, 30);
            var clientCloseTask = WaitForClientCloseAsync(context, connection, 5);

            try
            {
                await Task.WhenAny(keepAliveTask, clientCloseTask);
            }
            finally
            {
                connection.OnClose -= OnConnectionClosed;
                await _connectionRegistry.UnregisterAsync(connection.ConnectionId, 1000);
                _logger.LogInformation($"[SSE-MIDDLEWARE] SSE connection closed: {connection.ConnectionId}");
            }
        }

        private async Task StartKeepAliveLoopAsync(IStreamingConnection connection, int keepAliveIntervalSeconds = 30)
        {
            try
            {
                while (connection.State == StreamingConnectionState.Connected)
                {
                    await Task.Delay(TimeSpan.FromSeconds(keepAliveIntervalSeconds), CancellationToken.None);

                    if (connection.State == StreamingConnectionState.Connected)
                    {
                        await _sseHandler.SendCommentAsync(connection, "keepalive", CancellationToken.None);
                    }
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                _logger.LogWarning($"[SSE-MIDDLEWARE] Keep-alive error: {ex.Message}");
            }
        }

        private async Task WaitForClientCloseAsync(HttpListenerContext context, IStreamingConnection connection, int checkIntervalSeconds = 5)
        {
            try
            {
                var buffer = new byte[1];
                while (connection.State == StreamingConnectionState.Connected)
                {
                    var readTask = context.Request.InputStream.ReadAsync(buffer, 0, 1);
                    var timeoutTask = Task.Delay(TimeSpan.FromSeconds(checkIntervalSeconds));

                    var completedTask = await Task.WhenAny(readTask, timeoutTask);

                    if (completedTask == readTask && readTask.Result == 0)
                    {
                        _logger.LogDebug($"[SSE-MIDDLEWARE] Client closed connection: {connection.ConnectionId}");
                        break;
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogDebug($"[SSE-MIDDLEWARE] Client close wait error: {ex.Message}");
            }
        }

        private ValueTask OnConnectionClosed(IStreamingConnection connection)
        {
            _logger.LogInformation($"[SSE-MIDDLEWARE] Connection closed callback: {connection.ConnectionId}");
            return ValueTask.CompletedTask;
        }

        private string? GetTenantIdFromContext(HttpListenerContext context)
        {
            return context.GetItems().TryGetValue("TenantId", out var tenantId) ? tenantId as string : null;
        }
    }
}
