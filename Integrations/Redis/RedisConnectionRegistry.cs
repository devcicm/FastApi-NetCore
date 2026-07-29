using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FastApi_NetCore.Core.Interfaces;
using FastApi_NetCore.Core.Interfaces.Streaming;
using FastApi_NetCore.Core.Streaming;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FastApi_NetCore.Integrations.Redis
{
    public class RedisConnectionRegistry : IConnectionRegistry
    {
        private readonly ILoggerService _logger;
        private readonly IRedisAbstraction _redis;
        private readonly StreamingConnectionManager _localRegistry;
        private readonly string _instanceId;
        private const string ConnectionsKeyPrefix = "streaming:connections:";
        private const string TenantConnectionsKeyPrefix = "streaming:tenant:";

        public RedisConnectionRegistry(
            ILoggerService logger,
            IRedisAbstraction redis,
            int maxConnectionsPerTenant = 100)
        {
            _logger = logger;
            _redis = redis;
            _instanceId = Guid.NewGuid().ToString();
            _localRegistry = new StreamingConnectionManager(logger, maxConnectionsPerTenant);
        }

        public IReadOnlyCollection<IStreamingConnection> ActiveConnections => _localRegistry.ActiveConnections;
        public int ConnectionCount => _localRegistry.ConnectionCount;

        public async Task<IStreamingConnection?> GetConnectionAsync(string connectionId)
        {
            var local = await _localRegistry.GetConnectionAsync(connectionId);
            if (local != null)
                return local;

            var redisKey = $"{ConnectionsKeyPrefix}{connectionId}";
            var data = await _redis.GetAsync(redisKey);
            
            if (data == null)
                return null;

            _logger.LogDebug($"[REDIS-REGISTRY] Retrieved connection {connectionId} from Redis");
            return local;
        }

        public async Task<IStreamingConnection?> GetConnectionByTenantAsync(string tenantId)
        {
            return await _localRegistry.GetConnectionByTenantAsync(tenantId);
        }

        public async Task<IEnumerable<IStreamingConnection>> GetConnectionsByTenantAsync(string tenantId)
        {
            return await _localRegistry.GetConnectionsByTenantAsync(tenantId);
        }

        public async Task RegisterAsync(IStreamingConnection connection)
        {
            await _localRegistry.RegisterAsync(connection);

            var redisKey = $"{ConnectionsKeyPrefix}{connection.ConnectionId}";
            var connectionData = System.Text.Encoding.UTF8.GetBytes(
                System.Text.Json.JsonSerializer.Serialize(new
                {
                    connection.ConnectionId,
                    connection.TenantId,
                    connection.UserId,
                    InstanceId = _instanceId,
                    ConnectedAt = connection.ConnectedAt
                }));

            await _redis.SetAsync(redisKey, connectionData);

            if (!string.IsNullOrEmpty(connection.TenantId))
            {
                var tenantKey = $"{TenantConnectionsKeyPrefix}{connection.TenantId}";
                var existing = await _redis.GetAsync(tenantKey);
                var connections = existing != null 
                    ? System.Text.Json.JsonSerializer.Deserialize<List<string>>(System.Text.Encoding.UTF8.GetString(existing))
                    : new List<string>();
                
                connections?.Add(connection.ConnectionId);
                
                if (connections != null)
                    await _redis.SetAsync(tenantKey, 
                        System.Text.Encoding.UTF8.GetBytes(
                            System.Text.Json.JsonSerializer.Serialize(connections)));
            }

            _logger.LogInformation($"[REDIS-REGISTRY] Registered connection {connection.ConnectionId}");
        }

        public async Task UnregisterAsync(string connectionId, int closeCode = 1000)
        {
            if (_localRegistry.GetConnectionAsync(connectionId).Result is IStreamingConnection connection)
            {
                if (!string.IsNullOrEmpty(connection.TenantId))
                {
                    var tenantKey = $"{TenantConnectionsKeyPrefix}{connection.TenantId}";
                    var existing = await _redis.GetAsync(tenantKey);
                    
                    if (existing != null)
                    {
                        var connections = System.Text.Json.JsonSerializer.Deserialize<List<string>>(
                            System.Text.Encoding.UTF8.GetString(existing));
                        connections?.Remove(connectionId);
                        
                        if (connections != null && connections.Count > 0)
                        {
                            await _redis.SetAsync(tenantKey, 
                                System.Text.Encoding.UTF8.GetBytes(
                                    System.Text.Json.JsonSerializer.Serialize(connections)));
                        }
                        else
                        {
                            await _redis.DeleteAsync(tenantKey);
                        }
                    }
                }
            }

            var redisKey = $"{ConnectionsKeyPrefix}{connectionId}";
            await _redis.DeleteAsync(redisKey);

            await _localRegistry.UnregisterAsync(connectionId, closeCode);
            
            _logger.LogInformation($"[REDIS-REGISTRY] Unregistered connection {connectionId}");
        }

        public async Task BroadcastAsync(string message, CancellationToken ct = default)
        {
            var channels = ActiveConnections
                .GroupBy(c => c.TenantId ?? "global")
                .Select(g => g.Key);

            foreach (var channel in channels)
            {
                var messageBytes = System.Text.Encoding.UTF8.GetBytes(message);
                await _redis.PublishAsync($"streaming:broadcast:{channel}", messageBytes, ct);
            }

            await _localRegistry.BroadcastAsync(message, ct);
        }

        public async Task BroadcastExceptAsync(string connectionId, string message, CancellationToken ct = default)
        {
            await _localRegistry.BroadcastExceptAsync(connectionId, message, ct);
        }

        public Task<int> GetConnectionCountByTenantAsync(string tenantId)
        {
            return _localRegistry.GetConnectionCountByTenantAsync(tenantId);
        }

        public event Action<IStreamingConnection, int>? OnConnectionClosed
        {
            add => _localRegistry.OnConnectionClosed += value;
            remove => _localRegistry.OnConnectionClosed -= value;
        }

        public event Action<IStreamingConnection>? OnConnectionRegistered
        {
            add => _localRegistry.OnConnectionRegistered += value;
            remove => _localRegistry.OnConnectionRegistered -= value;
        }
    }
}
