using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace FastApi_NetCore.Core.Interfaces.Streaming
{
    public interface IConnectionRegistry
    {
        IReadOnlyCollection<IStreamingConnection> ActiveConnections { get; }
        int ConnectionCount { get; }
        
        Task<IStreamingConnection?> GetConnectionAsync(string connectionId);
        Task<IStreamingConnection?> GetConnectionByTenantAsync(string tenantId);
        Task<IEnumerable<IStreamingConnection>> GetConnectionsByTenantAsync(string tenantId);
        Task RegisterAsync(IStreamingConnection connection);
        Task UnregisterAsync(string connectionId, int closeCode = 1000);
        Task BroadcastAsync(string message, CancellationToken ct = default);
        Task BroadcastExceptAsync(string connectionId, string message, CancellationToken ct = default);
        Task<int> GetConnectionCountByTenantAsync(string tenantId);
        
        event Action<IStreamingConnection, int>? OnConnectionClosed;
        event Action<IStreamingConnection>? OnConnectionRegistered;
    }
}