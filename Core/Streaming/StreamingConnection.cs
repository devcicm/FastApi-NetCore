using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using FastApi_NetCore.Core.Attributes;
using FastApi_NetCore.Core.Interfaces;
using FastApi_NetCore.Core.Interfaces.Streaming;

namespace FastApi_NetCore.Core.Streaming
{
    public class StreamingConnection : IStreamingConnection
    {
        private readonly ILoggerService _logger;
        private readonly object _sendLock = new();
        private readonly StreamingOptionsAttribute? _options;
        private readonly Stream _outputStream;
        private readonly WebSocketFrameHandler? _frameHandler;
        
        private StreamingConnectionState _state;
        private bool _disposed;

        public string ConnectionId { get; }
        public string? TenantId { get; set; }
        public string? UserId { get; set; }
        public DateTime ConnectedAt { get; }
        
        public StreamingConnectionState State
        {
            get => _state;
            private set
            {
                if (_state != value)
                {
                    _state = value;
                    _logger.LogInformation($"[STREAMING] Connection {ConnectionId} state changed to {value}");
                }
            }
        }
        
        public StreamingType Type { get; }
        public Stream OutputStream => _outputStream;
        public WebSocketFrameHandler? FrameHandler => _frameHandler;

        public event Func<IStreamingConnection, ValueTask>? OnClose;
        public event Func<IStreamingConnection, byte[], ValueTask>? OnBinaryReceived;
        public event Func<IStreamingConnection, string, ValueTask>? OnTextReceived;
        public event Func<IStreamingConnection, ValueTask>? OnPingReceived;

        public StreamingConnection(
            string connectionId,
            StreamingType type,
            Stream outputStream,
            StreamingOptionsAttribute? options = null,
            ILoggerService? logger = null)
        {
            ConnectionId = connectionId;
            Type = type;
            _outputStream = outputStream;
            _options = options;
            ConnectedAt = DateTime.UtcNow;
            State = StreamingConnectionState.Connecting;
            
            _logger = logger ?? throw new InvalidOperationException("ILoggerService is required");
            
            if (type == StreamingType.WebSocket && _frameHandler != null)
            {
                _frameHandler = new WebSocketFrameHandler(_logger, new WebSocketProtocolValidator(
                    options?.MaxFrameSize ?? 65536));
            }
        }

        public StreamingConnection(
            string connectionId,
            StreamingType type,
            Stream outputStream,
            WebSocketFrameHandler frameHandler,
            StreamingOptionsAttribute? options = null,
            ILoggerService? logger = null)
        {
            ConnectionId = connectionId;
            Type = type;
            _outputStream = outputStream;
            _frameHandler = frameHandler;
            _options = options;
            ConnectedAt = DateTime.UtcNow;
            State = StreamingConnectionState.Connecting;
            
            _logger = logger ?? throw new InvalidOperationException("ILoggerService is required");
        }

        public void SetConnected()
        {
            State = StreamingConnectionState.Connected;
        }

        public async Task SendAsync(byte[] data, CancellationToken ct = default)
        {
            ThrowIfDisposed();
            ThrowIfNotConnected();

            if (Type == StreamingType.WebSocket && _frameHandler != null)
            {
                var frame = WebSocketFrame.CreateBinaryFrame(data);
                await _frameHandler.WriteFrameAsync(_outputStream, frame, ct);
            }
            else
            {
                lock (_sendLock)
                {
                    _outputStream.Write(data, 0, data.Length);
                }
            }
        }

        public async Task SendTextAsync(string text, CancellationToken ct = default)
        {
            ThrowIfDisposed();
            ThrowIfNotConnected();

            if (Type == StreamingType.WebSocket && _frameHandler != null)
            {
                var frame = WebSocketFrame.CreateTextFrame(text);
                await _frameHandler.WriteFrameAsync(_outputStream, frame, ct);
            }
            else
            {
                var data = System.Text.Encoding.UTF8.GetBytes(text);
                lock (_sendLock)
                {
                    _outputStream.Write(data, 0, data.Length);
                }
                await _outputStream.FlushAsync(ct);
            }
        }

        public async Task SendBinaryAsync(byte[] data, CancellationToken ct = default)
        {
            await SendAsync(data, ct);
        }

        public async Task CloseAsync(int code = 1000, string reason = "", CancellationToken ct = default)
        {
            if (_disposed || State == StreamingConnectionState.Closed || State == StreamingConnectionState.Closing)
                return;

            State = StreamingConnectionState.Closing;

            try
            {
                if (Type == StreamingType.WebSocket && _frameHandler != null)
                {
                    var closeFrame = WebSocketFrame.CreateCloseFrame(code, reason);
                    await _frameHandler.WriteFrameAsync(_outputStream, closeFrame, ct);
                }

                _outputStream.Close();
            }
            catch (Exception ex)
            {
                _logger.LogWarning($"[STREAMING] Error during close: {ex.Message}");
            }
            finally
            {
                State = StreamingConnectionState.Closed;
                await RaiseOnCloseAsync();
            }
        }

        public async Task SendPingAsync(CancellationToken ct = default)
        {
            ThrowIfDisposed();
            ThrowIfNotConnected();

            if (Type == StreamingType.WebSocket && _frameHandler != null)
            {
                var pingFrame = WebSocketFrame.CreatePingFrame();
                await _frameHandler.WriteFrameAsync(_outputStream, pingFrame, ct);
            }
        }

        public async Task SendPongAsync(byte[] pingData = null, CancellationToken ct = default)
        {
            ThrowIfDisposed();
            ThrowIfNotConnected();

            if (Type == StreamingType.WebSocket && _frameHandler != null)
            {
                var pongFrame = WebSocketFrame.CreatePongFrame(pingData);
                await _frameHandler.WriteFrameAsync(_outputStream, pongFrame, ct);
            }
        }

        public async Task HandleReceivedFrameAsync(WebSocketFrame frame)
        {
            switch (frame.OpCode)
            {
                case WebSocketOpCode.Text:
                    var text = frame.GetTextPayload();
                    if (OnTextReceived != null)
                        await OnTextReceived.Invoke(this, text);
                    break;

                case WebSocketOpCode.Binary:
                    if (OnBinaryReceived != null)
                        await OnBinaryReceived.Invoke(this, frame.Payload);
                    break;

                case WebSocketOpCode.Ping:
                    if (_options?.AutoReplyPing == true)
                    {
                        await SendPongAsync(frame.Payload, CancellationToken.None);
                    }
                    if (OnPingReceived != null)
                        await OnPingReceived.Invoke(this);
                    break;

                case WebSocketOpCode.Pong:
                    break;

                case WebSocketOpCode.Close:
                    await CloseAsync(1000, "Client initiated close");
                    break;

                case WebSocketOpCode.Continuation:
                    break;
            }
        }

        private async ValueTask RaiseOnCloseAsync()
        {
            try
            {
                if (OnClose != null)
                    await OnClose.Invoke(this);
            }
            catch (Exception ex)
            {
                _logger.LogError($"[STREAMING] Error in OnClose callback: {ex.Message}");
            }
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(StreamingConnection));
        }

        private void ThrowIfNotConnected()
        {
            if (State != StreamingConnectionState.Connected)
                throw new InvalidOperationException($"Connection is not connected. Current state: {State}");
        }

        public void Dispose()
        {
            if (!_disposed)
            {
                _disposed = true;
                State = StreamingConnectionState.Closed;

                try
                {
                    _outputStream?.Close();
                }
                catch
                {
                }
            }
        }
    }
}
