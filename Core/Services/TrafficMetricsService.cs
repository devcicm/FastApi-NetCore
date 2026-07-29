using FastApi_NetCore.Core.Interfaces;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace FastApi_NetCore.Core.Services
{
    public class TrafficMetricsService
    {
        private readonly ILoggerService _logger;
        private readonly ConcurrentDictionary<string, long> _requestsByEndpoint = new();
        private readonly ConcurrentDictionary<string, long> _requestsByTenant = new();
        private readonly ConcurrentDictionary<string, long> _bytesByEndpoint = new();
        private readonly ConcurrentQueue<double> _latencySamples = new();
        private readonly ConcurrentQueue<long> _requestsPerSecondSamples = new();
        private readonly ConcurrentDictionary<string, SseClient> _sseClients = new();
        private long _totalRequests;
        private long _totalBytesIn;
        private long _totalBytesOut;
        private long _totalErrors;
        private DateTime _lastSampleTime = DateTime.UtcNow;
        private long _requestsThisSecond;
        private readonly Timer _rpsCalculator;
        private readonly Timer _sseBroadcaster;
        private long _currentRps;
        private const int MaxLatencySamples = 10000;
        private const int MaxRpsSamples = 3600;

        public TrafficMetricsService(ILoggerService logger)
        {
            _logger = logger;
            _rpsCalculator = new Timer(CalculateRps, null, 1000, 1000);
            _sseBroadcaster = new Timer(BroadcastMetrics, null, 1000, 1000);
        }

        private void CalculateRps(object? state)
        {
            var now = DateTime.UtcNow;
            var elapsed = (now - _lastSampleTime).TotalSeconds;
            if (elapsed > 0)
            {
                _currentRps = Interlocked.Exchange(ref _requestsThisSecond, 0);
                _lastSampleTime = now;
                while (_requestsPerSecondSamples.Count >= MaxRpsSamples && _requestsPerSecondSamples.TryDequeue(out _)) { }
                _requestsPerSecondSamples.Enqueue(_currentRps);
            }
        }

        public void RecordRequest(string endpoint, string? tenantId, int bytesIn, int bytesOut, double latencyMs, bool isError = false)
        {
            Interlocked.Increment(ref _totalRequests);
            Interlocked.Add(ref _totalBytesIn, bytesIn);
            Interlocked.Add(ref _totalBytesOut, bytesOut);
            Interlocked.Increment(ref _requestsThisSecond);

            _requestsByEndpoint.AddOrUpdate(endpoint, 1, (_, c) => c + 1);
            _bytesByEndpoint.AddOrUpdate(endpoint, bytesOut, (_, c) => c + bytesOut);

            if (!string.IsNullOrEmpty(tenantId))
            {
                _requestsByTenant.AddOrUpdate(tenantId, 1, (_, c) => c + 1);
            }

            if (isError)
            {
                Interlocked.Increment(ref _totalErrors);
            }

            _latencySamples.Enqueue(latencyMs);
            TrimSamples();
        }

        private void TrimSamples()
        {
            while (_latencySamples.Count > MaxLatencySamples)
            {
                _latencySamples.TryDequeue(out _);
            }
        }

        public TrafficMetricsSnapshot GetSnapshot()
        {
            var latencyList = _latencySamples.ToArray();
            Array.Sort(latencyList);

            double avgLatency = latencyList.Length > 0 ? latencyList.Average() : 0;
            double p50 = latencyList.Length > 0 ? latencyList[latencyList.Length * 50 / 100] : 0;
            double p95 = latencyList.Length > 0 ? latencyList[latencyList.Length * 95 / 100] : 0;
            double p99 = latencyList.Length > 0 ? latencyList[latencyList.Length * 99 / 100] : 0;

            return new TrafficMetricsSnapshot
            {
                Timestamp = DateTime.UtcNow,
                TotalRequests = Interlocked.Read(ref _totalRequests),
                RequestsPerSecond = _currentRps,
                AverageLatencyMs = avgLatency,
                P50LatencyMs = p50,
                P95LatencyMs = p95,
                P99LatencyMs = p99,
                TotalBytesIn = Interlocked.Read(ref _totalBytesIn),
                TotalBytesOut = Interlocked.Read(ref _totalBytesOut),
                ErrorRate = Interlocked.Read(ref _totalRequests) > 0
                    ? (double)Interlocked.Read(ref _totalErrors) / Interlocked.Read(ref _totalRequests)
                    : 0,
                RequestsByEndpoint = _requestsByEndpoint.ToDictionary(kvp => kvp.Key, kvp => kvp.Value),
                RequestsByTenant = _requestsByTenant.ToDictionary(kvp => kvp.Key, kvp => kvp.Value),
                BytesByEndpoint = _bytesByEndpoint.ToDictionary(kvp => kvp.Key, kvp => kvp.Value)
            };
        }

        public void RegisterSseClient(string clientId, HttpListenerResponse response)
        {
            _sseClients[clientId] = new SseClient
            {
                Id = clientId,
                Response = response,
                ConnectedAt = DateTime.UtcNow
            };
            _logger.LogInformation($"[TRAFFIC-METRICS] SSE client registered: {clientId}. Total: {_sseClients.Count}");
        }

        public void UnregisterSseClient(string clientId)
        {
            _sseClients.TryRemove(clientId, out _);
            _logger.LogInformation($"[TRAFFIC-METRICS] SSE client unregistered: {clientId}. Total: {_sseClients.Count}");
        }

        private void BroadcastMetrics(object? state)
        {
            if (_sseClients.IsEmpty) return;

            var snapshot = GetSnapshot();
            var json = JsonSerializer.Serialize(snapshot, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            });

            var sseData = $"event: metrics\ndata: {json}\n\n";
            var bytes = Encoding.UTF8.GetBytes(sseData);

            var deadClients = new List<string>();

            foreach (var client in _sseClients)
            {
                try
                {
                    if (client.Value.Response.OutputStream.CanWrite)
                    {
                        client.Value.Response.OutputStream.WriteAsync(bytes, 0, bytes.Length).GetAwaiter().GetResult();
                    }
                    else
                    {
                        deadClients.Add(client.Key);
                    }
                }
                catch
                {
                    deadClients.Add(client.Key);
                }
            }

            foreach (var clientId in deadClients)
            {
                UnregisterSseClient(clientId);
            }
        }

        public void Reset()
        {
            _totalRequests = 0;
            _totalBytesIn = 0;
            _totalBytesOut = 0;
            _totalErrors = 0;
            _requestsByEndpoint.Clear();
            _requestsByTenant.Clear();
            _bytesByEndpoint.Clear();
            while (_latencySamples.TryDequeue(out _)) { }
            while (_requestsPerSecondSamples.TryDequeue(out _)) { }
            _logger.LogInformation("[TRAFFIC-METRICS] Metrics reset");
        }

        public void Dispose()
        {
            _rpsCalculator?.Dispose();
            _sseBroadcaster?.Dispose();
        }

        private class SseClient
        {
            public string Id { get; set; } = string.Empty;
            public HttpListenerResponse Response { get; set; } = null!;
            public DateTime ConnectedAt { get; set; }
        }
    }

    public class TrafficMetricsSnapshot
    {
        public DateTime Timestamp { get; set; }
        public long TotalRequests { get; set; }
        public long RequestsPerSecond { get; set; }
        public double AverageLatencyMs { get; set; }
        public double P50LatencyMs { get; set; }
        public double P95LatencyMs { get; set; }
        public double P99LatencyMs { get; set; }
        public long TotalBytesIn { get; set; }
        public long TotalBytesOut { get; set; }
        public double ErrorRate { get; set; }
        public Dictionary<string, long> RequestsByEndpoint { get; set; } = new();
        public Dictionary<string, long> RequestsByTenant { get; set; } = new();
        public Dictionary<string, long> BytesByEndpoint { get; set; } = new();
    }
}
