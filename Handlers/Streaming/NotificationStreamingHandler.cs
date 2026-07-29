using System;
using global::System.Text.Json;
using System.Threading.Tasks;
using FastApi_NetCore.Core.Attributes;
using FastApi_NetCore.Core.Interfaces;
using FastApi_NetCore.Core.Interfaces.Streaming;
using FastApi_NetCore.Core.Streaming;
using FastApi_NetCore.Core.Utils.Pooling;
using Microsoft.Extensions.Logging;

namespace FastApi_NetCore.Handlers.Streaming
{
    [WebSocket("/ws/notifications", "graphql-ws", "mqtt")]
    [StreamingOptions(
        BufferSize = 8192, 
        KeepAliveIntervalSeconds = 30,
        MaxConnectionsPerTenant = 50,
        EnablePingPong = true)]
    internal class NotificationStreamingHandler : BaseStreamingHandler
    {
        private readonly ILoggerService _logger;
        
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = false
        };

        public NotificationStreamingHandler(
            ILoggerService logger,
            IConnectionRegistry connectionRegistry)
            : base(logger, connectionRegistry)
        {
            _logger = logger;
        }

        public override async Task OnConnectedAsync(IStreamingConnection connection)
        {
            await base.OnConnectedAsync(connection);

            var pooled = MemoryStreamPool.Shared.Acquire();
            try
            {
                var stream = pooled.AsStream();
                await JsonSerializer.SerializeAsync(stream, new
                {
                    type = "connection_established",
                    connectionId = connection.ConnectionId,
                    tenantId = connection.TenantId,
                    supportedSubscriptions = new[] { "user.notifications", "system.alerts", "data.changes" },
                    timestamp = DateTime.UtcNow
                }, JsonOptions);

                await connection.SendTextAsync(global::System.Text.Encoding.UTF8.GetString(pooled.Buffer.Span.Slice(0, pooled.Length)));
            }
            finally
            {
                pooled.Reset();
                MemoryStreamPool.Shared.Release(pooled);
            }
            LogInfo($"Notification WebSocket connected: {connection.ConnectionId}, tenant: {connection.TenantId}");
        }

        public override async Task OnMessageReceivedAsync(IStreamingConnection connection, string message)
        {
            await base.OnMessageReceivedAsync(connection, message);
            
            try
            {
                using var doc = JsonDocument.Parse(message);
                var root = doc.RootElement;

                if (root.TryGetProperty("type", out var typeElement))
                {
                    var messageType = typeElement.GetString();

                    switch (messageType)
                    {
                        case "subscribe":
                            await HandleSubscribeAsync(connection, root);
                            break;
                        case "unsubscribe":
                            await HandleUnsubscribeAsync(connection, root);
                            break;
                        case "ping":
                            {
                                var pongStream = MemoryStreamPool.Shared.Acquire();
                                try
                                {
                                    var stream = pongStream.AsStream();
                                    await JsonSerializer.SerializeAsync(stream, new
                                    {
                                        type = "pong",
                                        timestamp = DateTime.UtcNow
                                    }, JsonOptions);
                                    await connection.SendTextAsync(global::System.Text.Encoding.UTF8.GetString(pongStream.Buffer.Span.Slice(0, pongStream.Length)));
                                }
                                finally
                                {
                                    pongStream.Reset();
                                    MemoryStreamPool.Shared.Release(pongStream);
                                }
                            }
                            break;
                        default:
                            await SendErrorAsync(connection, $"Unknown message type: {messageType}");
                            break;
                    }
                }
            }
            catch (Exception ex)
            {
                LogError($"Error processing message: {ex.Message}");
                await SendErrorAsync(connection, $"Invalid message format: {ex.Message}");
            }
        }

        private async Task HandleSubscribeAsync(IStreamingConnection connection, JsonElement root)
        {
            if (!root.TryGetProperty("channel", out var channelElement))
            {
                await SendErrorAsync(connection, "Missing 'channel' field in subscribe message");
                return;
            }

            var channel = channelElement.GetString();
            LogInfo($"Connection {connection.ConnectionId} subscribed to channel: {channel}");

            var pooled = MemoryStreamPool.Shared.Acquire();
            try
            {
                var stream = pooled.AsStream();
                await JsonSerializer.SerializeAsync(stream, new
                {
                    type = "subscribed",
                    channel = channel,
                    timestamp = DateTime.UtcNow
                }, JsonOptions);
                await connection.SendTextAsync(global::System.Text.Encoding.UTF8.GetString(pooled.Buffer.Span.Slice(0, pooled.Length)));
            }
            finally
            {
                pooled.Reset();
                MemoryStreamPool.Shared.Release(pooled);
            }
        }

        private async Task HandleUnsubscribeAsync(IStreamingConnection connection, JsonElement root)
        {
            if (!root.TryGetProperty("channel", out var channelElement))
            {
                await SendErrorAsync(connection, "Missing 'channel' field in unsubscribe message");
                return;
            }

            var channel = channelElement.GetString();
            LogInfo($"Connection {connection.ConnectionId} unsubscribed from channel: {channel}");

            var pooled = MemoryStreamPool.Shared.Acquire();
            try
            {
                var stream = pooled.AsStream();
                await JsonSerializer.SerializeAsync(stream, new
                {
                    type = "unsubscribed",
                    channel = channel,
                    timestamp = DateTime.UtcNow
                }, JsonOptions);
                await connection.SendTextAsync(global::System.Text.Encoding.UTF8.GetString(pooled.Buffer.Span.Slice(0, pooled.Length)));
            }
            finally
            {
                pooled.Reset();
                MemoryStreamPool.Shared.Release(pooled);
            }
        }

        private async Task SendErrorAsync(IStreamingConnection connection, string error)
        {
            var pooled = MemoryStreamPool.Shared.Acquire();
            try
            {
                var stream = pooled.AsStream();
                await JsonSerializer.SerializeAsync(stream, new
                {
                    type = "error",
                    message = error,
                    timestamp = DateTime.UtcNow
                }, JsonOptions);
                await connection.SendTextAsync(global::System.Text.Encoding.UTF8.GetString(pooled.Buffer.Span.Slice(0, pooled.Length)));
            }
            finally
            {
                pooled.Reset();
                MemoryStreamPool.Shared.Release(pooled);
            }
        }

        public async Task BroadcastNotificationAsync(string tenantId, string channel, object notification)
        {
            var connections = await _connectionRegistry.GetConnectionsByTenantAsync(tenantId);

            var pooled = MemoryStreamPool.Shared.Acquire();
            try
            {
                var stream = pooled.AsStream();
                await JsonSerializer.SerializeAsync(stream, new
                {
                    type = "notification",
                    channel = channel,
                    data = notification,
                    timestamp = DateTime.UtcNow
                }, JsonOptions);
                var payload = global::System.Text.Encoding.UTF8.GetString(pooled.Buffer.Span.Slice(0, pooled.Length));

                foreach (var conn in connections)
                {
                    if (conn.State == StreamingConnectionState.Connected)
                    {
                        await conn.SendTextAsync(payload);
                    }
                }
            }
            finally
            {
                pooled.Reset();
                MemoryStreamPool.Shared.Release(pooled);
            }
        }

        public override async Task OnDisconnectedAsync(IStreamingConnection connection, int closeCode)
        {
            await base.OnDisconnectedAsync(connection, closeCode);
            LogInfo($"Notification WebSocket disconnected: {connection.ConnectionId}, closeCode: {closeCode}");
        }
    }
}
