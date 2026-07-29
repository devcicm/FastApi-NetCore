using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using global::System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using FastApi_NetCore.Core.Attributes;
using FastApi_NetCore.Core.Interfaces;
using FastApi_NetCore.Core.Interfaces.Streaming;
using FastApi_NetCore.Core.Streaming;
using FastApi_NetCore.Core.Utils.Pooling;
using Microsoft.Extensions.Logging;

namespace FastApi_NetCore.Handlers.Streaming
{
    [Sse("/sse/datafeed", "price_update", "trade_executed", "market_status")]
    [StreamingOptions(
        BufferSize = 16384,
        KeepAliveIntervalSeconds = 20,
        MaxConnectionsPerTenant = 200)]
    internal class DataFeedStreamingHandler : BaseStreamingHandler
    {
        private readonly ILoggerService _logger;
        private readonly Random _random = new();
        private Timer? _broadcasterTimer;
        private readonly ConcurrentDictionary<string, IStreamingConnection> _activeConnections = new();
        private readonly object _timerLock = new();

        private readonly string[] _symbols = { "AAPL", "GOOGL", "MSFT", "AMZN", "TSLA", "META", "NVDA" };
        private readonly string[] _intervals = { "1m", "5m", "15m", "1h", "4h", "1d" };

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = false
        };

        public DataFeedStreamingHandler(
            ILoggerService logger,
            IConnectionRegistry connectionRegistry)
            : base(logger, connectionRegistry)
        {
            _logger = logger;
        }

        public override async Task OnConnectedAsync(IStreamingConnection connection)
        {
            await base.OnConnectedAsync(connection);

            _activeConnections[connection.ConnectionId] = connection;

            var pooled = MemoryStreamPool.Shared.Acquire();
            try
            {
                var stream = pooled.AsStream();
                await JsonSerializer.SerializeAsync(stream, new
                {
                    type = "connection_established",
                    connectionId = connection.ConnectionId,
                    tenantId = connection.TenantId,
                    availableSymbols = _symbols,
                    availableIntervals = _intervals,
                    timestamp = DateTime.UtcNow
                }, JsonOptions);
                await SendEventAsync(connection.ConnectionId, "system", global::System.Text.Encoding.UTF8.GetString(pooled.Buffer.Span.Slice(0, pooled.Length)));
            }
            finally
            {
                pooled.Reset();
                MemoryStreamPool.Shared.Release(pooled);
            }
            LogInfo($"DataFeed SSE client connected: {connection.ConnectionId}. Total active: {_activeConnections.Count}");

            EnsureBroadcasterStarted();
        }

        private void EnsureBroadcasterStarted()
        {
            lock (_timerLock)
            {
                if (_broadcasterTimer == null)
                {
                    _broadcasterTimer = new Timer(
                        BroadcastPriceUpdate,
                        null,
                        TimeSpan.FromSeconds(2),
                        TimeSpan.FromSeconds(5));
                    LogInfo("Price broadcaster timer started");
                }
            }
        }

        private void BroadcastPriceUpdate(object? state)
        {
            _ = BroadcastPriceUpdateCoreAsync(state);
        }

        private async Task BroadcastPriceUpdateCoreAsync(object? state)
        {
            if (_activeConnections.IsEmpty)
            {
                return;
            }

            try
            {
                var symbol = _symbols[_random.Next(_symbols.Length)];
                var basePrice = 100.0 + _random.NextDouble() * 400;
                var change = (_random.NextDouble() - 0.5) * 10;

                var priceData = new
                {
                    symbol = symbol,
                    price = Math.Round(basePrice, 2),
                    change = Math.Round(change, 2),
                    changePercent = Math.Round((change / basePrice) * 100, 2),
                    volume = _random.Next(100000, 10000000),
                    timestamp = DateTime.UtcNow
                };

                var pooled = MemoryStreamPool.Shared.Acquire();
                string eventData;
                try
                {
                    var stream = pooled.AsStream();
                    await JsonSerializer.SerializeAsync(stream, priceData, JsonOptions);
                    eventData = global::System.Text.Encoding.UTF8.GetString(pooled.Buffer.Span.Slice(0, pooled.Length));
                }
                finally
                {
                    pooled.Reset();
                    MemoryStreamPool.Shared.Release(pooled);
                }

                var deadConnections = new List<string>();

                foreach (var kvp in _activeConnections)
                {
                    try
                    {
                        if (kvp.Value.State == StreamingConnectionState.Connected)
                        {
                            await SendEventAsync(kvp.Key, "price_update", eventData);
                        }
                        else
                        {
                            deadConnections.Add(kvp.Key);
                        }
                    }
                    catch (Exception ex)
                    {
                        LogError($"Failed to send price update to {kvp.Key}: {ex.Message}");
                        deadConnections.Add(kvp.Key);
                    }
                }

                foreach (var connId in deadConnections)
                {
                    _activeConnections.TryRemove(connId, out _);
                }

                if (deadConnections.Count > 0)
                {
                    LogInfo($"Cleaned up {deadConnections.Count} dead connections. Remaining: {_activeConnections.Count}");
                }
            }
            catch (Exception ex)
            {
                LogError($"Error broadcasting price update: {ex.Message}");
            }
        }

        public override async Task OnDisconnectedAsync(IStreamingConnection connection, int closeCode)
        {
            _activeConnections.TryRemove(connection.ConnectionId, out _);
            LogInfo($"DataFeed SSE client disconnected: {connection.ConnectionId}, closeCode: {closeCode}. Remaining: {_activeConnections.Count}");

            await base.OnDisconnectedAsync(connection, closeCode);

            if (_activeConnections.IsEmpty)
            {
                lock (_timerLock)
                {
                    _broadcasterTimer?.Dispose();
                    _broadcasterTimer = null;
                    LogInfo("Price broadcaster timer stopped - no active connections");
                }
            }
        }

        public override async Task OnErrorAsync(IStreamingConnection connection, Exception exception)
        {
            _activeConnections.TryRemove(connection.ConnectionId, out _);
            await base.OnErrorAsync(connection, exception);
            LogError($"DataFeed SSE error on {connection.ConnectionId}: {exception.Message}");
        }

        public async Task BroadcastMarketStatusAsync(string status, string reason)
        {
            var pooled = MemoryStreamPool.Shared.Acquire();
            string marketEvent;
            try
            {
                var stream = pooled.AsStream();
                await JsonSerializer.SerializeAsync(stream, new
                {
                    type = "market_status",
                    status = status,
                    reason = reason,
                    timestamp = DateTime.UtcNow
                }, JsonOptions);
                marketEvent = global::System.Text.Encoding.UTF8.GetString(pooled.Buffer.Span.Slice(0, pooled.Length));
            }
            finally
            {
                pooled.Reset();
                MemoryStreamPool.Shared.Release(pooled);
            }

            foreach (var kvp in _activeConnections)
            {
                try
                {
                    if (kvp.Value.State == StreamingConnectionState.Connected)
                    {
                        await SendEventAsync(kvp.Key, "market_status", marketEvent);
                    }
                }
                catch (Exception ex)
                {
                    LogError($"Failed to send market status to {kvp.Key}: {ex.Message}");
                }
            }
        }
    }
}
