using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using FastApi_NetCore.Core.Attributes;
using FastApi_NetCore.Core.Interfaces;
using FastApi_NetCore.Core.Interfaces.Streaming;
using FastApi_NetCore.Core.Streaming;
using Microsoft.Extensions.Logging;

namespace FastApi_NetCore.Handlers.Demo.Streaming
{
    [WebSocket("/ws/echo")]
    [StreamingOptions(BufferSize = 4096, KeepAliveIntervalSeconds = 30)]
    internal class EchoWebSocketHandler : BaseStreamingHandler
    {
        private readonly ILoggerService _logger;

        public EchoWebSocketHandler(
            ILoggerService logger,
            IConnectionRegistry connectionRegistry)
            : base(logger, connectionRegistry)
        {
            _logger = logger;
        }

        public override async Task OnConnectedAsync(IStreamingConnection connection)
        {
            await base.OnConnectedAsync(connection);
            
            var welcomeMessage = global::System.Text.Json.JsonSerializer.Serialize(new
            {
                type = "connection_established",
                connectionId = connection.ConnectionId,
                message = "Welcome to Echo WebSocket! Send any message and I'll echo it back.",
                timestamp = DateTime.UtcNow
            });
            
            await connection.SendTextAsync(welcomeMessage);
            LogInfo($"Echo WebSocket client connected: {connection.ConnectionId}");
        }

        public override async Task OnMessageReceivedAsync(IStreamingConnection connection, string message)
        {
            await base.OnMessageReceivedAsync(connection, message);
            
            LogInfo($"Received message from {connection.ConnectionId}: {message}");

            var echoResponse = global::System.Text.Json.JsonSerializer.Serialize(new
            {
                type = "echo",
                originalMessage = message,
                echoedAt = DateTime.UtcNow,
                connectionId = connection.ConnectionId
            });

            await connection.SendTextAsync(echoResponse);
        }

        public override async Task OnDisconnectedAsync(IStreamingConnection connection, int closeCode)
        {
            await base.OnDisconnectedAsync(connection, closeCode);
            LogInfo($"Echo WebSocket client disconnected: {connection.ConnectionId}, closeCode: {closeCode}");
        }

        public override async Task OnErrorAsync(IStreamingConnection connection, Exception exception)
        {
            await base.OnErrorAsync(connection, exception);
            LogError($"Echo WebSocket error on {connection.ConnectionId}: {exception.Message}");
        }
    }
}
