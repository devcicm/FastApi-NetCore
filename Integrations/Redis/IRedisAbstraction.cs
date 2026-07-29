using System;
using System.Threading;
using System.Threading.Tasks;

namespace FastApi_NetCore.Integrations.Redis
{
    public interface IRedisAbstraction : IDisposable
    {
        bool IsConnected { get; }
        
        Task<bool> ConnectAsync(CancellationToken ct = default);
        Task DisconnectAsync();
        
        Task PublishAsync(string channel, byte[] message, CancellationToken ct = default);
        Task<byte[]> SubscribeAsync(string channel, Func<byte[], Task> handler, CancellationToken ct = default);
        
        Task<bool> SetAsync(string key, byte[] value, TimeSpan? expiry = null, CancellationToken ct = default);
        Task<byte[]?> GetAsync(string key, CancellationToken ct = default);
        Task<bool> DeleteAsync(string key, CancellationToken ct = default);
        Task<bool> ExistsAsync(string key, CancellationToken ct = default);
        
        Task<long> IncrementAsync(string key, CancellationToken ct = default);
        Task<long> DecrementAsync(string key, CancellationToken ct = default);
        
        Task<string[]> GetConnectedClientsAsync(CancellationToken ct = default);
        
        event Action<string>? OnDisconnected;
        event Action<string>? OnReconnected;
    }
}
