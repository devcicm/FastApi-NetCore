using System;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using FastApi_NetCore.Core.Interfaces;
using FastApi_NetCore.Core.Interfaces.Streaming;

namespace FastApi_NetCore.Core.Streaming
{
    /// <summary>
    /// Adapts the managed HttpListener WebSocket to the shared streaming registry.
    /// </summary>
    public sealed class ManagedWebSocketConnection : IStreamingConnection
    {
        private readonly WebSocket _socket;
        private readonly ILoggerService _logger;
        private readonly SemaphoreSlim _sendLock = new(1, 1);
        private StreamingConnectionState _state = StreamingConnectionState.Connecting;

        public ManagedWebSocketConnection(string connectionId, WebSocket socket, ILoggerService logger)
        {
            ConnectionId = connectionId;
            _socket = socket;
            _logger = logger;
            ConnectedAt = DateTime.UtcNow;
        }

        public string ConnectionId { get; }
        public string? TenantId { get; set; }
        public string? UserId { get; set; }
        public StreamingConnectionState State => _state;
        public StreamingType Type => StreamingType.WebSocket;
        public DateTime ConnectedAt { get; }
        public Stream OutputStream => Stream.Null;
        public event Func<IStreamingConnection, ValueTask>? OnClose;
        public event Func<IStreamingConnection, byte[], ValueTask>? OnBinaryReceived;
        public event Func<IStreamingConnection, string, ValueTask>? OnTextReceived;
        public event Func<IStreamingConnection, ValueTask>? OnPingReceived;

        public void SetConnected() => _state = StreamingConnectionState.Connected;
        public Task SendAsync(byte[] data, CancellationToken ct = default) => SendBinaryAsync(data, ct);
        public Task SendTextAsync(string text, CancellationToken ct = default) => SendAsyncInternal(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, ct);
        public Task SendBinaryAsync(byte[] data, CancellationToken ct = default) => SendAsyncInternal(data, WebSocketMessageType.Binary, ct);

        public async Task CloseAsync(int code = 1000, string reason = "", CancellationToken ct = default)
        {
            if (_state is StreamingConnectionState.Closed or StreamingConnectionState.Closing) return;
            _state = StreamingConnectionState.Closing;
            try
            {
                if (_socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
                    await _socket.CloseOutputAsync((WebSocketCloseStatus)code, reason, ct);
            }
            catch (Exception ex)
            {
                _logger.LogWarning($"[MANAGED-WS] Close failed for {ConnectionId}: {ex.Message}");
            }
            finally
            {
                _state = StreamingConnectionState.Closed;
                if (OnClose != null) await OnClose(this);
            }
        }

        // System.Net.WebSockets owns control ping/pong frames.
        public Task SendPingAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task SendPongAsync(byte[] pingData = null, CancellationToken ct = default) => Task.CompletedTask;

        public async Task DispatchReceivedAsync(WebSocketReceiveResult result, byte[] data)
        {
            if (result.MessageType == WebSocketMessageType.Text && OnTextReceived != null)
                await OnTextReceived(this, Encoding.UTF8.GetString(data));
            else if (result.MessageType == WebSocketMessageType.Binary && OnBinaryReceived != null)
                await OnBinaryReceived(this, data);
        }

        private async Task SendAsyncInternal(byte[] data, WebSocketMessageType type, CancellationToken ct)
        {
            if (_state != StreamingConnectionState.Connected || _socket.State != WebSocketState.Open)
                throw new InvalidOperationException("WebSocket connection is not open");
            await _sendLock.WaitAsync(ct);
            try { await _socket.SendAsync(new ArraySegment<byte>(data), type, true, ct); }
            finally { _sendLock.Release(); }
        }
    }
}
