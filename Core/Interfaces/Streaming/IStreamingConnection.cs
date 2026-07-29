using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace FastApi_NetCore.Core.Interfaces.Streaming
{
    public interface IStreamingConnection
    {
        string ConnectionId { get; }
        string? TenantId { get; set; }
        string? UserId { get; set; }
        StreamingConnectionState State { get; }
        StreamingType Type { get; }
        DateTime ConnectedAt { get; }
        Stream OutputStream { get; }
        TimeSpan Elapsed => DateTime.UtcNow - ConnectedAt;
        
        void SetConnected();
        
        Task SendAsync(byte[] data, CancellationToken ct = default);
        Task SendTextAsync(string text, CancellationToken ct = default);
        Task SendBinaryAsync(byte[] data, CancellationToken ct = default);
        Task CloseAsync(int code = 1000, string reason = "", CancellationToken ct = default);
        Task SendPingAsync(CancellationToken ct = default);
        Task SendPongAsync(byte[] pingData = null, CancellationToken ct = default);
        
        event Func<IStreamingConnection, ValueTask>? OnClose;
        event Func<IStreamingConnection, byte[], ValueTask>? OnBinaryReceived;
        event Func<IStreamingConnection, string, ValueTask>? OnTextReceived;
        event Func<IStreamingConnection, ValueTask>? OnPingReceived;
    }
}