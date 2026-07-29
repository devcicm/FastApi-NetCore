using System;
using global::System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using FastApi_NetCore.Core.Attributes;
using FastApi_NetCore.Core.Interfaces;
using FastApi_NetCore.Core.Interfaces.Streaming;
using FastApi_NetCore.Core.Streaming;
using FastApi_NetCore.Core.Utils.Pooling;
using Microsoft.Extensions.Logging;

namespace FastApi_NetCore.Handlers.Demo.Streaming
{
    [Sse("/sse/events", "heartbeat", "notification", "alert", "data_update")]
    [StreamingOptions(BufferSize = 4096, KeepAliveIntervalSeconds = 15)]
    internal class LiveEventsSseHandler : BaseStreamingHandler
    {
        private readonly ILoggerService _logger;
        private Timer? _eventTimer;
        private readonly Random _random = new();
        private readonly string[] _eventTypes = { "heartbeat", "notification", "alert", "data_update" };
        private readonly string[] _sampleMessages = 
        {
            "System is running normally",
            "New user registered",
            "Configuration updated",
            "Performance metrics collected",
            "Security scan completed"
        };
        
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = false
        };

        public LiveEventsSseHandler(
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
                    message = "Welcome to Live Events SSE! You will receive periodic events.",
                    supportedEvents = _eventTypes,
                    timestamp = DateTime.UtcNow
                }, JsonOptions);
                await SendEventAsync(connection.ConnectionId, "system", global::System.Text.Encoding.UTF8.GetString(pooled.Buffer.Span.Slice(0, pooled.Length)));
            }
            finally
            {
                pooled.Reset();
                MemoryStreamPool.Shared.Release(pooled);
            }
            LogInfo($"Live Events SSE client connected: {connection.ConnectionId}");

            StartEventGenerator(connection);
        }

        private void StartEventGenerator(IStreamingConnection connection)
        {
            _eventTimer?.Dispose();
            _eventTimer = new Timer(async _ =>
            {
                try
                {
                    if (connection.State != StreamingConnectionState.Connected)
                    {
                        return;
                    }

                    var eventType = _eventTypes[_random.Next(_eventTypes.Length)];
                    var message = _sampleMessages[_random.Next(_sampleMessages.Length)];

                    var pooled = MemoryStreamPool.Shared.Acquire();
                    string eventData;
                    try
                    {
                        var stream = pooled.AsStream();
                        await JsonSerializer.SerializeAsync(stream, new
                        {
                            type = eventType,
                            message = message,
                            timestamp = DateTime.UtcNow,
                            connectionId = connection.ConnectionId,
                            sequenceNumber = _random.Next(1000)
                        }, JsonOptions);
                        eventData = global::System.Text.Encoding.UTF8.GetString(pooled.Buffer.Span.Slice(0, pooled.Length));
                    }
                    finally
                    {
                        pooled.Reset();
                        MemoryStreamPool.Shared.Release(pooled);
                    }

                    await SendEventAsync(connection.ConnectionId, eventType, eventData);
                }
                catch (Exception ex)
                {
                    LogError($"Error generating event: {ex.Message}");
                }
            }, null, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10));
        }

        public override async Task OnDisconnectedAsync(IStreamingConnection connection, int closeCode)
        {
            _eventTimer?.Dispose();
            _eventTimer = null;
            
            await base.OnDisconnectedAsync(connection, closeCode);
            LogInfo($"Live Events SSE client disconnected: {connection.ConnectionId}, closeCode: {closeCode}");
        }

        public override async Task OnErrorAsync(IStreamingConnection connection, Exception exception)
        {
            _eventTimer?.Dispose();
            _eventTimer = null;
            await base.OnErrorAsync(connection, exception);
            LogError($"Live Events SSE error on {connection.ConnectionId}: {exception.Message}");
        }
    }
}
