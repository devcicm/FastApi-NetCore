using System;
using System.IO;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using FastApi_NetCore.Core.Interfaces;
using FastApi_NetCore.Core.Interfaces.Streaming;
using Microsoft.Extensions.Logging;

namespace FastApi_NetCore.Core.Streaming
{
    public abstract class BaseStreamingHandler
    {
        protected readonly ILoggerService _logger;
        protected readonly IConnectionRegistry _connectionRegistry;

        protected BaseStreamingHandler(ILoggerService logger, IConnectionRegistry connectionRegistry)
        {
            _logger = logger;
            _connectionRegistry = connectionRegistry;
        }

        protected IStreamingConnection? CurrentConnection { get; private set; }

        public virtual async Task OnConnectedAsync(IStreamingConnection connection)
        {
            _logger.LogInformation($"[{GetType().Name}] Client connected: {connection.ConnectionId}");
            CurrentConnection = connection;
            await Task.CompletedTask;
        }

        public virtual async Task OnDisconnectedAsync(IStreamingConnection connection, int closeCode)
        {
            _logger.LogInformation($"[{GetType().Name}] Client disconnected: {connection.ConnectionId}, closeCode: {closeCode}");
            await Task.CompletedTask;
        }

        public virtual async Task OnMessageReceivedAsync(IStreamingConnection connection, string message)
        {
            _logger.LogDebug($"[{GetType().Name}] Message from {connection.ConnectionId}: {message}");
            await Task.CompletedTask;
        }

        public virtual async Task OnBinaryReceivedAsync(IStreamingConnection connection, byte[] data)
        {
            _logger.LogDebug($"[{GetType().Name}] Binary data from {connection.ConnectionId}: {data.Length} bytes");
            await Task.CompletedTask;
        }

        public virtual async Task OnErrorAsync(IStreamingConnection connection, Exception exception)
        {
            _logger.LogError($"[{GetType().Name}] Error on connection {connection.ConnectionId}: {exception.Message}");
            await Task.CompletedTask;
        }

        public virtual async Task OnPingAsync(IStreamingConnection connection)
        {
            await Task.CompletedTask;
        }

        protected async Task SendEventAsync(string eventId, string eventType, string data, CancellationToken ct = default)
        {
            if (CurrentConnection == null)
                throw new InvalidOperationException("No active connection");

            if (CurrentConnection.Type == StreamingType.ServerSentEvents && CurrentConnection is StreamingConnection sseConn)
            {
                var handler = new SseConnectionHandler(_logger, new SseEventFormatter(), _connectionRegistry);
                await handler.SendEventAsync(CurrentConnection, eventId, eventType, data, ct);
            }
            else
            {
                var payload = System.Text.Json.JsonSerializer.Serialize(new { id = eventId, type = eventType, data });
                await CurrentConnection.SendTextAsync(payload, ct);
            }
        }

        protected async Task BroadcastToAllAsync(string message, CancellationToken ct = default)
        {
            await _connectionRegistry.BroadcastAsync(message, ct);
        }

        protected async Task BroadcastExceptSelfAsync(string message, CancellationToken ct = default)
        {
            if (CurrentConnection == null) return;
            await _connectionRegistry.BroadcastExceptAsync(CurrentConnection.ConnectionId, message, ct);
        }

        protected async Task SendToConnectionAsync(string connectionId, string message, CancellationToken ct = default)
        {
            var connection = await _connectionRegistry.GetConnectionAsync(connectionId);
            if (connection != null)
            {
                await connection.SendTextAsync(message, ct);
            }
        }

        protected void LogInfo(string message)
        {
            _logger.LogInformation($"[{GetType().Name}] {message}");
        }

        protected void LogWarning(string message)
        {
            _logger.LogWarning($"[{GetType().Name}] {message}");
        }

        protected void LogError(string message)
        {
            _logger.LogError($"[{GetType().Name}] {message}");
        }

        protected void LogDebug(string message)
        {
            _logger.LogDebug($"[{GetType().Name}] {message}");
        }
    }
}
