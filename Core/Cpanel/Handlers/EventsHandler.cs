using FastApi_NetCore.Core.Interfaces;
using FastApi_NetCore.Core.Interfaces.Observability;
using FastApi_NetCore.Core.Notifications;
using FastApi_NetCore.Features.Logging;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace FastApi_NetCore.Core.Cpanel.Handlers
{
    public class EventsHandler : IDisposable
    {
        private readonly ILoggerService _logger;
        private readonly ITracer _tracer;
        private readonly IMetricsCollector _metrics;
        private readonly string _dataPath;
        private readonly NotificationPublisher _publisher;
        private readonly ConcurrentQueue<NotificationMessage> _eventStore;
        private readonly ConcurrentDictionary<string, SseClient> _sseClients;
        private readonly Timer? _saveTimer;
        private Task? _inMemoryProcessorTask;
        private CancellationTokenSource? _processorCts;
        private bool _disposed;

        public EventsHandler(ILoggerService logger, string dataPath, NotificationPublisher publisher, IMetricsCollector metrics, ITracer tracer)
        {
            _logger = logger;
            _dataPath = dataPath;
            _publisher = publisher;
            _metrics = metrics;
            _tracer = tracer;
            _eventStore = new ConcurrentQueue<NotificationMessage>();
            _sseClients = new ConcurrentDictionary<string, SseClient>();
            _saveTimer = new Timer(_ => SaveEventsSafely(), null, TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(30));
            LoadEvents();
        }

        private void SaveEventsSafely()
        {
            try
            {
                SaveEvents();
            }
            catch (Exception ex)
            {
                _logger.LogError($"[EVENTS] Error saving events: {ex.Message}");
            }
        }

        private void LoadEvents()
        {
            var filePath = Path.Combine(_dataPath, "events.json");
            if (File.Exists(filePath))
            {
                try
                {
                    var json = File.ReadAllText(filePath);
                    var events = JsonSerializer.Deserialize<List<NotificationMessage>>(json, new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    });
                    if (events != null)
                    {
                        foreach (var evt in events.TakeLast(1000))
                        {
                            _eventStore.Enqueue(evt);
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError($"[EVENTS] Error loading events: {ex.Message}");
                }
            }
        }

        private void SaveEvents()
        {
            var filePath = Path.Combine(_dataPath, "events.json");
            var events = _eventStore.TakeLast(1000).ToList();
            var json = JsonSerializer.Serialize(events, new JsonSerializerOptions
            {
                WriteIndented = true,
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            });
            File.WriteAllText(filePath, json);
        }

        public async Task HandleListAsync(HttpListenerContext context)
        {
            if (context.Request.HttpMethod != "GET")
            {
                await WriteJsonResponse(context.Response, 405, new { error = "Method Not Allowed" });
                return;
            }

            var queryString = context.Request.QueryString;
            var typeFilter = queryString["type"];
            var severityFilter = queryString["severity"];
            var fromStr = queryString["from"];
            var toStr = queryString["to"];
            var limitStr = queryString["limit"];

            var query = _eventStore.AsEnumerable();

            if (!string.IsNullOrEmpty(typeFilter) && Enum.TryParse<EventType>(typeFilter, true, out var eventType))
            {
                query = query.Where(e => e.EventType == eventType);
            }

            if (!string.IsNullOrEmpty(severityFilter) && Enum.TryParse<NotificationSeverity>(severityFilter, true, out var severity))
            {
                query = query.Where(e => e.Severity == severity);
            }

            if (!string.IsNullOrEmpty(fromStr) && DateTime.TryParse(fromStr, out var fromDate))
            {
                query = query.Where(e => e.Timestamp >= fromDate);
            }

            if (!string.IsNullOrEmpty(toStr) && DateTime.TryParse(toStr, out var toDate))
            {
                query = query.Where(e => e.Timestamp <= toDate);
            }

            var limit = 100;
            if (!string.IsNullOrEmpty(limitStr) && int.TryParse(limitStr, out var parsedLimit))
            {
                limit = Math.Min(parsedLimit, 1000);
            }

            var events = query.TakeLast(limit).Reverse().ToList();

            await WriteJsonResponse(context.Response, 200, new
            {
                events = events,
                total = events.Count
            });
        }

        public async Task HandleGetAsync(HttpListenerContext context, string id)
        {
            if (context.Request.HttpMethod != "GET")
            {
                await WriteJsonResponse(context.Response, 405, new { error = "Method Not Allowed" });
                return;
            }

            var evt = _eventStore.FirstOrDefault(e => e.Id == id);
            if (evt == null)
            {
                await WriteJsonResponse(context.Response, 404, new { error = "Event not found" });
                return;
            }

            await WriteJsonResponse(context.Response, 200, evt);
        }

        public async Task HandleStatsAsync(HttpListenerContext context)
        {
            if (context.Request.HttpMethod != "GET")
            {
                await WriteJsonResponse(context.Response, 405, new { error = "Method Not Allowed" });
                return;
            }

            var events = _eventStore.ToList();
            var now = DateTime.UtcNow;
            var oneHourAgo = now.AddHours(-1);

            var stats = new
            {
                total = events.Count,
                last24h = events.Count(e => e.Timestamp >= now.AddHours(-24)),
                last1h = events.Count(e => e.Timestamp >= oneHourAgo),
                byType = events.GroupBy(e => e.EventType)
                    .ToDictionary(g => g.Key.ToString(), g => g.Count()),
                bySeverity = events.GroupBy(e => e.Severity)
                    .ToDictionary(g => g.Key.ToString(), g => g.Count()),
                eventsPerMinute = events.Where(e => e.Timestamp >= oneHourAgo)
                    .GroupBy(e => new { e.Timestamp.Minute, e.Timestamp.Hour })
                    .Average(g => g.Count()),
                topTypes = events.GroupBy(e => e.Type)
                    .OrderByDescending(g => g.Count())
                    .Take(5)
                    .ToDictionary(g => g.Key, g => g.Count())
            };

            await WriteJsonResponse(context.Response, 200, stats);
        }

        public async Task HandleSseStreamAsync(HttpListenerContext context)
        {
            var stopwatch = Stopwatch.StartNew();
            using var trace = _tracer.StartTrace("EventsHandler.SSEStream", tags: new Dictionary<string, object> { ["client_ip"] = context.Request.RemoteEndPoint?.Address.ToString() ?? "unknown" });

            context.Response.ContentType = "text/event-stream";
            context.Response.Headers["Cache-Control"] = "no-cache";
            context.Response.Headers["Connection"] = "keep-alive";

            var clientId = Guid.NewGuid().ToString("N");
            var client = new SseClient
            {
                Id = clientId,
                Response = context.Response,
                ConnectedAt = DateTime.UtcNow
            };

            _sseClients[clientId] = client;

            _metrics.IncrementCounter("cpanel.sse.connections.total", 1);
            _metrics.IncrementCounter("cpanel.sse.connections.active", 1);
            StructuredLogger.LogSystemHealth(_logger, "CPANEL-SSE", "CLIENT_CONNECTED",
                new Dictionary<string, object> { ["client_id"] = clientId, ["ip"] = context.Request.RemoteEndPoint?.Address.ToString() ?? "unknown" });
            _logger.LogInformation($"[EVENTS-SSE] Client connected: {clientId} from {context.Request.RemoteEndPoint?.Address}");

            var cts = new CancellationTokenSource();
            var lastKeepAlive = DateTime.UtcNow;

            try
            {
                while (!cts.Token.IsCancellationRequested)
                {
                    if (context.Response.OutputStream.CanWrite)
                    {
                        var elapsed = (DateTime.UtcNow - lastKeepAlive).TotalSeconds;
                        if (elapsed >= 25)
                        {
                            try
                            {
                                var ping = Encoding.UTF8.GetBytes(": keepalive\n\n");
                                await context.Response.OutputStream.WriteAsync(ping, cts.Token);
                                lastKeepAlive = DateTime.UtcNow;
                                _metrics.IncrementCounter("cpanel.sse.keepalive.sent", 1);
                            }
                            catch (OperationCanceledException)
                            {
                                throw;
                            }
                            catch
                            {
                                break;
                            }
                        }
                    }

                    try
                    {
                        await Task.Delay(5000, cts.Token);
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                _logger.LogError($"[EVENTS-SSE] Error for {clientId}: {ex.Message}");
            }
            finally
            {
                _sseClients.TryRemove(clientId, out _);
                try
                {
                    context.Response.Close();
                }
                catch { }

                _metrics.IncrementCounter("cpanel.sse.connections.active", -1);
                _metrics.IncrementCounter("cpanel.sse.connections.disconnected", 1);
                stopwatch.Stop();

                StructuredLogger.LogSystemHealth(_logger, "CPANEL-SSE", "CLIENT_DISCONNECTED",
                    new Dictionary<string, object> { ["client_id"] = clientId, ["duration_seconds"] = (DateTime.UtcNow - client.ConnectedAt).TotalSeconds });
                StructuredLogger.LogPerformanceMetric(_logger, "SSEConnectionDuration", stopwatch.ElapsedMilliseconds);
                _logger.LogInformation($"[EVENTS-SSE] Client disconnected: {clientId} after {stopwatch.ElapsedMilliseconds}ms");
                trace.SetStatus(TraceStatus.Success);
            }
        }

        public async Task BroadcastEventAsync(NotificationMessage message)
        {
            using var trace = _tracer.StartTrace("EventsHandler.BroadcastEvent", tags: new Dictionary<string, object>
            {
                ["event_type"] = message.EventType.ToString(),
                ["severity"] = message.Severity.ToString()
            });

            _eventStore.Enqueue(message);

            if (_eventStore.Count > 10000)
            {
                while (_eventStore.Count > 10000)
                {
                    _eventStore.TryDequeue(out _);
                }
            }

            var eventData = new
            {
                eventId = message.Id,
                eventType = message.EventType.ToString().ToLower(),
                type = message.Type,
                title = message.Title,
                body = message.Body,
                severity = message.Severity.ToString().ToLower(),
                timestamp = message.Timestamp,
                tenantId = message.TenantId,
                metadata = message.Metadata
            };

            var json = JsonSerializer.Serialize(eventData, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            });
            var eventType = message.EventType.ToString().ToLower().Replace(" ", "_");
            var sseData = $"event: {eventType}\ndata: {json}\n\n";
            var bytes = Encoding.UTF8.GetBytes(sseData);

            var clients = _sseClients.Values.ToList();
            var successfulDeliveries = 0;
            var failedDeliveries = 0;

            foreach (var client in clients)
            {
                try
                {
                    if (client.Response.OutputStream.CanWrite)
                    {
                        await client.Response.OutputStream.WriteAsync(bytes);
                        await client.Response.OutputStream.FlushAsync();
                        successfulDeliveries++;
                    }
                }
                catch (ObjectDisposedException)
                {
                    failedDeliveries++;
                    _sseClients.TryRemove(client.Id, out _);
                }
                catch (Exception)
                {
                    failedDeliveries++;
                    _sseClients.TryRemove(client.Id, out _);
                }
            }

            _metrics.IncrementCounter("cpanel.events.broadcast.total", 1, new KeyValuePair<string, object?>("event_type", message.EventType.ToString()));
            _metrics.IncrementCounter("cpanel.events.broadcast.delivered", successfulDeliveries);
            _metrics.IncrementCounter("cpanel.events.broadcast.failed", failedDeliveries);

            if (failedDeliveries > 0)
            {
                StructuredLogger.LogSecurityEvent(_logger, "sse_delivery_failures", $"Failed to deliver event {message.Id} to {failedDeliveries} clients", null, null);
            }
        }

        public Task StartInMemoryChannelProcessor(CancellationToken externalCt)
        {
            _processorCts = CancellationTokenSource.CreateLinkedTokenSource(externalCt);
            _inMemoryProcessorTask = Task.Run(async () =>
            {
                try
                {
                    while (!_processorCts.Token.IsCancellationRequested)
                    {
                        try
                        {
                            var message = await _publisher.ReadAsync(_processorCts.Token);
                            await BroadcastEventAsync(message);
                        }
                        catch (OperationCanceledException) when (!_processorCts.Token.IsCancellationRequested)
                        {
                            break;
                        }
                        catch (OperationCanceledException)
                        {
                            break;
                        }
                        catch (Exception ex)
                        {
                            StructuredLogger.LogSystemHealth(_logger, "CPANEL-EVENTS", "ERROR",
                                new Dictionary<string, object> { ["error"] = ex.Message, ["component"] = "InMemoryChannelProcessor" });
                            _logger.LogError($"[EVENTS] Error processing in-memory channel: {ex.Message}");
                            await Task.Delay(1000, _processorCts.Token);
                        }
                    }
                }
                finally
                {
                    StructuredLogger.LogSystemHealth(_logger, "CPANEL-EVENTS", "STOPPED",
                        new Dictionary<string, object> { ["component"] = "InMemoryChannelProcessor" });
                }
            }, _processorCts.Token);

            return _inMemoryProcessorTask;
        }

        public async Task StopInMemoryChannelProcessorAsync()
        {
            if (_processorCts != null)
            {
                await _processorCts.CancelAsync();
            }

            if (_inMemoryProcessorTask != null)
            {
                try
                {
                    await _inMemoryProcessorTask.WaitAsync(TimeSpan.FromSeconds(5));
                }
                catch (TimeoutException)
                {
                    _logger.LogWarning("[EVENTS] InMemoryChannelProcessor stop timed out");
                }
                catch (Exception ex)
                {
                    _logger.LogError($"[EVENTS] InMemoryChannelProcessor stop error: {ex.Message}");
                }
            }
        }

        public static async Task WriteJsonResponse(HttpListenerResponse response, int statusCode, object? data)
        {
            response.StatusCode = statusCode;
            response.ContentType = "application/json; charset=utf-8";
            response.Headers["Cache-Control"] = "no-cache";

            if (data != null)
            {
                var json = JsonSerializer.Serialize(data, new JsonSerializerOptions
                {
                    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                    DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
                });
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

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            _saveTimer?.Dispose();
            _processorCts?.Cancel();
            _processorCts?.Dispose();

            foreach (var client in _sseClients.Values)
            {
                try
                {
                    client.Response.Close();
                }
                catch { }
            }
            _sseClients.Clear();

            GC.SuppressFinalize(this);
        }
    }
}
