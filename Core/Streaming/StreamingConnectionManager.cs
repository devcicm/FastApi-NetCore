using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FastApi_NetCore.Core.Interfaces;
using FastApi_NetCore.Core.Interfaces.Streaming;
using Microsoft.Extensions.Logging;

namespace FastApi_NetCore.Core.Streaming
{
    public class StreamingConnectionManager : IConnectionRegistry
    {
        private readonly ILoggerService _logger;
        private readonly ConcurrentDictionary<string, IStreamingConnection> _connections;
        private readonly ConcurrentDictionary<string, List<string>> _tenantConnections;
        private readonly object _tenantLock = new();
        private readonly int _maxConnectionsPerTenant;

        public StreamingConnectionManager(ILoggerService logger, int maxConnectionsPerTenant = 100)
        {
            _logger = logger;
            _connections = new ConcurrentDictionary<string, IStreamingConnection>();
            _tenantConnections = new ConcurrentDictionary<string, List<string>>();
            _maxConnectionsPerTenant = maxConnectionsPerTenant;
        }

        public IReadOnlyCollection<IStreamingConnection> ActiveConnections => 
            _connections.Values.ToList().AsReadOnly();

        public int ConnectionCount => _connections.Count;

        public Task<IStreamingConnection?> GetConnectionAsync(string connectionId)
        {
            _connections.TryGetValue(connectionId, out var connection);
            return Task.FromResult(connection);
        }

        public Task<IStreamingConnection?> GetConnectionByTenantAsync(string tenantId)
        {
            if (string.IsNullOrEmpty(tenantId))
                return Task.FromResult<IStreamingConnection?>(null);

            if (_tenantConnections.TryGetValue(tenantId, out var connections))
            {
                var firstConnectionId = connections.FirstOrDefault();
                if (firstConnectionId != null && _connections.TryGetValue(firstConnectionId, out var connection))
                {
                    return Task.FromResult<IStreamingConnection?>(connection);
                }
            }

            return Task.FromResult<IStreamingConnection?>(null);
        }

        public Task<IEnumerable<IStreamingConnection>> GetConnectionsByTenantAsync(string tenantId)
        {
            if (string.IsNullOrEmpty(tenantId))
                return Task.FromResult<IEnumerable<IStreamingConnection>>(Array.Empty<IStreamingConnection>());

            if (_tenantConnections.TryGetValue(tenantId, out var connections))
            {
                var result = connections
                    .Where(id => _connections.TryGetValue(id, out var conn))
                    .Select(id => _connections[id])
                    .ToList();
                return Task.FromResult<IEnumerable<IStreamingConnection>>(result);
            }

            return Task.FromResult<IEnumerable<IStreamingConnection>>(Array.Empty<IStreamingConnection>());
        }

        public async Task RegisterAsync(IStreamingConnection connection)
        {
            if (string.IsNullOrEmpty(connection.ConnectionId))
                throw new ArgumentException("ConnectionId cannot be null or empty", nameof(connection));

            if (!_connections.TryAdd(connection.ConnectionId, connection))
            {
                _logger.LogWarning($"[STREAMING-MGR] Failed to register connection {connection.ConnectionId} - already exists");
                return;
            }

            if (!string.IsNullOrEmpty(connection.TenantId))
            {
                lock (_tenantLock)
                {
                    if (!_tenantConnections.TryGetValue(connection.TenantId, out var list))
                    {
                        list = new List<string>();
                        _tenantConnections[connection.TenantId] = list;
                    }

                    if (list.Count >= _maxConnectionsPerTenant)
                    {
                        _connections.TryRemove(connection.ConnectionId, out _);
                        throw new InvalidOperationException(
                            $"Maximum connections ({_maxConnectionsPerTenant}) reached for tenant {connection.TenantId}");
                    }

                    list.Add(connection.ConnectionId);
                }
            }

            connection.OnClose += HandleConnectionClosed;

            _logger.LogInformation($"[STREAMING-MGR] Registered connection {connection.ConnectionId} for tenant {connection.TenantId ?? "unknown"}");
            OnConnectionRegistered?.Invoke(connection);
        }

        public async Task UnregisterAsync(string connectionId, int closeCode = 1000)
        {
            if (!_connections.TryRemove(connectionId, out var connection))
            {
                _logger.LogWarning($"[STREAMING-MGR] Connection {connectionId} not found for unregister");
                return;
            }

            if (!string.IsNullOrEmpty(connection.TenantId))
            {
                lock (_tenantLock)
                {
                    if (_tenantConnections.TryGetValue(connection.TenantId, out var list))
                    {
                        list.Remove(connectionId);
                        if (list.Count == 0)
                        {
                            _tenantConnections.TryRemove(connection.TenantId, out _);
                        }
                    }
                }
            }

            connection.OnClose -= HandleConnectionClosed;

            _logger.LogInformation($"[STREAMING-MGR] Unregistered connection {connectionId} with close code {closeCode}");
            
            await Task.CompletedTask;
            OnConnectionClosed?.Invoke(connection, closeCode);
        }

        public async Task BroadcastAsync(string message, CancellationToken ct = default)
        {
            var tasks = _connections.Values
                .Where(c => c.State == StreamingConnectionState.Connected)
                .Select(c => c.SendTextAsync(message, ct));

            await Task.WhenAll(tasks);
            
            _logger.LogDebug($"[STREAMING-MGR] Broadcast message to {_connections.Count} connections");
        }

        public async Task BroadcastExceptAsync(string connectionId, string message, CancellationToken ct = default)
        {
            var tasks = _connections.Values
                .Where(c => c.ConnectionId != connectionId && c.State == StreamingConnectionState.Connected)
                .Select(c => c.SendTextAsync(message, ct));

            await Task.WhenAll(tasks);
            
            _logger.LogDebug($"[STREAMING-MGR] Broadcast message to {_connections.Count - 1} connections (excluding {connectionId})");
        }

        public Task<int> GetConnectionCountByTenantAsync(string tenantId)
        {
            if (string.IsNullOrEmpty(tenantId))
                return Task.FromResult(0);

            lock (_tenantLock)
            {
                if (_tenantConnections.TryGetValue(tenantId, out var list))
                {
                    return Task.FromResult(list.Count);
                }
            }

            return Task.FromResult(0);
        }

        private async ValueTask HandleConnectionClosed(IStreamingConnection connection)
        {
            await UnregisterAsync(connection.ConnectionId, 1000);
        }

        public event Action<IStreamingConnection, int>? OnConnectionClosed;
        public event Action<IStreamingConnection>? OnConnectionRegistered;
    }
}
