using FastApi_NetCore.Core.Interfaces;
using FastApi_NetCore.Core.Models;
using FastApi_NetCore.Core.Services;
using FastApi_NetCore.Core.Utils.Pooling;
using FastApi_NetCore.Features.RateLimit;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace FastApi_NetCore.Core.Cpanel.Handlers
{
    public class TrafficHandler
    {
        private readonly ILoggerService _logger;
        private readonly IRateLimitService _rateLimitService;
        private readonly TrafficMetricsService _metricsService;
        private readonly ConcurrentDictionary<string, SseClient> _sseClients = new();

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        private static long _requestIdCounter;

        public TrafficHandler(
            ILoggerService logger,
            IRateLimitService rateLimitService,
            TrafficMetricsService metricsService)
        {
            _logger = logger;
            _rateLimitService = rateLimitService;
            _metricsService = metricsService;
        }

        public async Task HandleHealthAsync(HttpListenerContext context)
        {
            if (context.Request.HttpMethod != "GET")
            {
                await WriteJsonResponse(context.Response, 405, new { error = "Method Not Allowed" });
                return;
            }

            var health = new
            {
                status = "Healthy",
                timestamp = DateTime.UtcNow,
                uptime = Environment.TickCount64,
                memory = new
                {
                    workingSet = Environment.WorkingSet,
                    managedMemory = GC.GetTotalMemory(false),
                    totalMemory = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes
                },
                threads = ThreadPool.ThreadCount,
                rateLimitBypassed = _rateLimitService.IsBypassed,
                activeConnections = _sseClients.Count
            };

            await WriteJsonResponse(context.Response, 200, health);
        }

        public async Task HandleGetTrafficConfigAsync(HttpListenerContext context)
        {
            if (context.Request.HttpMethod != "GET")
            {
                await WriteJsonResponse(context.Response, 405, new { error = "Method Not Allowed" });
                return;
            }

            var config = new
            {
                rateLimitBypassed = _rateLimitService.IsBypassed,
                bypassDurationMinutes = 0,
                availableEndpoints = new[] { "/api/ingest/{tenantId}", "/api/health" }
            };

            await WriteJsonResponse(context.Response, 200, config);
        }

        public async Task HandleUpdateTrafficConfigAsync(HttpListenerContext context)
        {
            if (context.Request.HttpMethod != "PUT")
            {
                await WriteJsonResponse(context.Response, 405, new { error = "Method Not Allowed" });
                return;
            }

            try
            {
                using var reader = new StreamReader(context.Request.InputStream);
                var body = await reader.ReadToEndAsync();
                var request = JsonSerializer.Deserialize<TrafficConfigRequest>(body, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

                if (request == null)
                {
                    await WriteJsonResponse(context.Response, 400, new { error = "Invalid request body" });
                    return;
                }

                if (request.Bypass.HasValue)
                {
                    if (request.Bypass.Value)
                    {
                        var duration = request.DurationMinutes.HasValue
                            ? TimeSpan.FromMinutes(request.DurationMinutes.Value)
                            : TimeSpan.FromMinutes(10);
                        _rateLimitService.EnableBypass(duration);
                        _logger.LogWarning($"[TRAFFIC] Rate limit BYPASS ENABLED for {duration.TotalMinutes} minutes");
                    }
                    else
                    {
                        _rateLimitService.DisableBypass();
                        _logger.LogInformation("[TRAFFIC] Rate limit BYPASS DISABLED");
                    }
                }

                if (request.ResetMetrics == true)
                {
                    _metricsService.Reset();
                }

                await WriteJsonResponse(context.Response, 200, new
                {
                    success = true,
                    rateLimitBypassed = _rateLimitService.IsBypassed,
                    message = _rateLimitService.IsBypassed
                        ? $"Rate limit bypass enabled"
                        : "Rate limit bypass disabled"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError($"[TRAFFIC] Config update error: {ex.Message}");
                await WriteJsonResponse(context.Response, 500, new { error = "Internal server error" });
            }
        }

        public async Task HandleMetricsRealtimeAsync(HttpListenerContext context)
        {
            if (context.Request.HttpMethod != "GET")
            {
                await WriteJsonResponse(context.Response, 405, new { error = "Method Not Allowed" });
                return;
            }

            var clientId = Guid.NewGuid().ToString("N");
            var response = context.Response;
            response.ContentType = "text/event-stream";
            response.Headers["Cache-Control"] = "no-cache";
            response.Headers["Connection"] = "keep-alive";

            _metricsService.RegisterSseClient(clientId, response);

            _logger.LogInformation($"[TRAFFIC] SSE metrics stream started for client {clientId}");

            try
            {
                var cts = new CancellationTokenSource();

                while (!cts.Token.IsCancellationRequested)
                {
                    var snapshot = _metricsService.GetSnapshot();
                    var json = JsonSerializer.Serialize(snapshot, new JsonSerializerOptions
                    {
                        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
                    });

                    var sseData = $"event: metrics\ndata: {json}\n\n";
                    var bytes = Encoding.UTF8.GetBytes(sseData);

                    try
                    {
                        await response.OutputStream.WriteAsync(bytes, 0, bytes.Length, cts.Token);
                        await response.OutputStream.FlushAsync(cts.Token);
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }

                    await Task.Delay(1000, cts.Token);
                }
            }
            finally
            {
                _metricsService.UnregisterSseClient(clientId);
                _logger.LogInformation($"[TRAFFIC] SSE metrics stream closed for client {clientId}");
            }
        }

        public async Task HandleIngestAsync(HttpListenerContext context, string tenantId)
        {
            if (context.Request.HttpMethod != "POST")
            {
                await WriteJsonResponse(context.Response, 405, new { error = "Method Not Allowed" });
                return;
            }

            var stopwatch = Stopwatch.StartNew();

            try
            {
                var bytesIn = (int)context.Request.ContentLength64;
                var buffer = BufferPool.Shared.Rent(bytesIn > 0 ? bytesIn : 4096);
                var pooledStream = MemoryStreamPool.Shared.Acquire();

                try
                {
                    int bytesRead;
                    var ms = pooledStream.AsStream();
                    bytesRead = await context.Request.InputStream.ReadAsync(buffer);
                    if (bytesRead > 0)
                        ms.Write(buffer, 0, bytesRead);
                    ms.Position = 0;

                    using var doc = JsonDocument.Parse(ms);
                    var root = doc.RootElement;

                    if (!root.TryGetProperty("dataPoints", out var dataPointsElement) ||
                        dataPointsElement.ValueKind != JsonValueKind.Array)
                    {
                        await WriteJsonResponse(context.Response, 400, new { error = "Invalid ingest data: missing or invalid dataPoints" });
                        return;
                    }

                    var batchId = root.TryGetProperty("batchId", out var bid) && bid.ValueKind == JsonValueKind.String
                        ? bid.GetString() ?? Interlocked.Increment(ref _requestIdCounter).ToString("X16")
                        : Interlocked.Increment(ref _requestIdCounter).ToString("X16");

                    var dataPointsCount = dataPointsElement.GetArrayLength();
                    var dataPoints = new List<DataPoint>(dataPointsCount > 0 ? dataPointsCount : 4);
                    foreach (var pointElement in dataPointsElement.EnumerateArray())
                    {
                        var metric = pointElement.TryGetProperty("metric", out var m) && m.ValueKind == JsonValueKind.String
                            ? m.GetString() ?? "unknown" : "unknown";

                        var value = pointElement.TryGetProperty("value", out var v) && v.ValueKind == JsonValueKind.Number
                            ? v.GetDouble() : 0;

                        var timestamp = pointElement.TryGetProperty("timestamp", out var ts)
                            ? ts.TryGetDateTime(out var dt) ? dt : (DateTime?)null : null;

                        Dictionary<string, string>? tags = null;
                        if (pointElement.TryGetProperty("tags", out var tagsElement) && tagsElement.ValueKind == JsonValueKind.Object)
                        {
                            tags = new Dictionary<string, string>();
                            foreach (var tagProp in tagsElement.EnumerateObject())
                            {
                                if (tagProp.Value.ValueKind == JsonValueKind.String)
                                    tags[tagProp.Name] = tagProp.Value.GetString() ?? string.Empty;
                            }
                        }

                        dataPoints.Add(new DataPoint
                        {
                            Metric = metric,
                            Value = value,
                            Timestamp = timestamp,
                            Tags = tags
                        });
                    }

                    var responseData = new IngestResponse(
                        true,
                        batchId,
                        dataPoints.Count,
                        stopwatch.ElapsedMilliseconds,
                        tenantId
                    );

                    _metricsService.RecordRequest(
                        "/api/ingest",
                        tenantId,
                        bytesRead,
                        0,
                        stopwatch.ElapsedMilliseconds,
                        false
                    );

                    await WriteJsonResponse(context.Response, 200, responseData);
                }
                finally
                {
                    pooledStream.Reset();
                    MemoryStreamPool.Shared.Release(pooledStream);
                    BufferPool.Shared.Return(buffer);
                }
            }
            catch (JsonException ex)
            {
                stopwatch.Stop();
                _logger.LogError($"[TRAFFIC] JSON parse error: {ex.Message}");
                _metricsService.RecordRequest("/api/ingest", tenantId, 0, 0, stopwatch.ElapsedMilliseconds, true);
                await WriteJsonResponse(context.Response, 400, new { error = $"Invalid JSON: {ex.Message}" });
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                _logger.LogError($"[TRAFFIC] Ingest error: {ex.Message}");
                _metricsService.RecordRequest("/api/ingest", tenantId, 0, 0, stopwatch.ElapsedMilliseconds, true);
                await WriteJsonResponse(context.Response, 500, new { error = "Internal server error" });
            }
        }

        public static async Task WriteJsonResponse(HttpListenerResponse response, int statusCode, object? data)
        {
            response.StatusCode = statusCode;
            response.ContentType = "application/json; charset=utf-8";
            response.Headers["Cache-Control"] = "no-cache";

            if (data != null)
            {
                var json = JsonSerializer.Serialize(data, JsonOptions);
                var bytes = Encoding.UTF8.GetBytes(json);
                response.ContentLength64 = bytes.Length;
                await response.OutputStream.WriteAsync(bytes);
            }
            else
            {
                response.ContentLength64 = 0;
            }
        }

        private class SseClient
        {
            public string Id { get; set; } = string.Empty;
            public HttpListenerResponse Response { get; set; } = null!;
            public DateTime ConnectedAt { get; set; }
        }
    }

    public record TrafficConfigRequest(bool? Bypass, int? DurationMinutes, bool? ResetMetrics);

    public record IngestResponse(bool Success, string BatchId, int PointsReceived, double ProcessingTimeMs, string TenantId);

    public readonly struct DataPoint
    {
        public required string Metric { get; init; }
        public required double Value { get; init; }
        public Dictionary<string, string>? Tags { get; init; }
        public DateTime? Timestamp { get; init; }
    }
}
