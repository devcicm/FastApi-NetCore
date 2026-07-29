using FastApi_NetCore.Core.Cpanel.Configuration;
using FastApi_NetCore.Core.Cpanel.Handlers;
using FastApi_NetCore.Core.Interfaces;
using FastApi_NetCore.Core.Interfaces.Observability;
using FastApi_NetCore.Core.Notifications;
using FastApi_NetCore.Core.Services;
using FastApi_NetCore.Features.Logging;
using FastApi_NetCore.Features.RateLimit;
using Microsoft.Extensions.Hosting;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace FastApi_NetCore.Core.Cpanel
{
    public class CpanelService : IHostedService, IDisposable
    {
        private readonly ILoggerService _logger;
        private readonly ITracer _tracer;
        private readonly IMetricsCollector _metrics;
        private readonly CpanelConfig _config;
        private readonly IServiceProvider _serviceProvider;
        private readonly string _dataPath;
        private CpanelServerProvider? _server;
        private Timer? _healthTimer;
        private NotificationPublisher? _publisher;
        private NotificationDispatcher? _dispatcher;
        private InMemoryNotificationChannel? _inMemoryChannel;
        private EventsHandler? _eventsHandler;
        private TrafficHandler? _trafficHandler;
        private TrafficMetricsService? _trafficMetricsService;
        private CancellationTokenSource? _cts;
        private Task? _sampleEventsTask;

        private long _totalEventsGenerated;
        private long _totalRequestsHandled;
        private long _activeSseConnections;
        private volatile bool _disposed;

        public CpanelService(
            CpanelConfig config,
            ILoggerService logger,
            ITracer tracer,
            IMetricsCollector metrics,
            IServiceProvider serviceProvider)
        {
            _config = config;
            _logger = logger;
            _tracer = tracer;
            _metrics = metrics;
            _serviceProvider = serviceProvider;
            _dataPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Core", "Cpanel", "Data");
            InitializeMetrics();
            EnsureDataDirectory();
        }

        private void InitializeMetrics()
        {
            _metrics.SetGauge("cpanel.events.total", 0);
            _metrics.SetGauge("cpanel.requests.total", 0);
            _metrics.SetGauge("cpanel.sse.connections.active", 0);
            _metrics.SetGauge("cpanel.server.status", 0);
        }

        private void EnsureDataDirectory()
        {
            if (!Directory.Exists(_dataPath))
            {
                Directory.CreateDirectory(_dataPath);
                StructuredLogger.LogSystemHealth(_logger, "CPANEL", "INITIALIZING", new Dictionary<string, object> { ["component"] = "DataDirectory", ["path"] = _dataPath });
            }
        }

        public async Task StartAsync(CancellationToken cancellationToken)
        {
            using var trace = _tracer.StartTrace("CpanelService.Start", tags: new Dictionary<string, object> { ["port"] = _config.Port, ["enabled"] = _config.Enabled });

            if (!_config.Enabled)
            {
                StructuredLogger.LogSystemHealth(_logger, "CPANEL", "DISABLED", null);
                _logger.LogInformation("[CPANEL] Service is disabled in configuration");
                return;
            }

            try
            {
                StructuredLogger.LogSystemHealth(_logger, "CPANEL", "STARTING", new Dictionary<string, object> { ["port"] = _config.Port });
                _logger.LogInformation("[CPANEL] Starting CPanel service...");
                _cts = new CancellationTokenSource();

                _publisher = new NotificationPublisher(_logger, 10000);
                _inMemoryChannel = new InMemoryNotificationChannel(10000);
                _dispatcher = new NotificationDispatcher(_publisher, _logger);

                var consoleChannel = new ConsoleNotificationChannel(_logger);
                consoleChannel.Configure(new ChannelConfig
                {
                    Enabled = _config.NotificationChannels?.Console?.Enabled ?? true,
                    MinSeverity = NotificationSeverity.Warning,
                    EventTypes = new()
                });
                _dispatcher.AddChannel(consoleChannel);

                var webhookChannel = new WebhookNotificationChannel(_logger);
                webhookChannel.Configure(new ChannelConfig
                {
                    Enabled = false,
                    MinSeverity = NotificationSeverity.Error,
                    EventTypes = new(),
                    ExtraSettings = new() { ["Url"] = "http://localhost:9000/webhook" }
                });
                _dispatcher.AddChannel(webhookChannel);

                var emailChannel = new EmailNotificationChannel(_logger);
                emailChannel.Configure(new ChannelConfig
                {
                    Enabled = false,
                    MinSeverity = NotificationSeverity.Critical,
                    EventTypes = new()
                });
                _dispatcher.AddChannel(emailChannel);

                _dispatcher.AddChannel(_inMemoryChannel);

                _dispatcher.Start();

                var authHandler = new AuthHandler(_logger, _config);
                var statusHandler = new StatusHandler(_logger, new System.Collections.Concurrent.ConcurrentQueue<CpanelEvent>());
                var tenantHandler = new TenantHandler(_logger, _dataPath);
                var contractHandler = new ContractHandler(_logger, _dataPath);
                var wafHandler = new WafHandler(_logger, _dataPath);
                var settingsHandler = new SettingsHandler(_logger, _dataPath);

                _eventsHandler = new EventsHandler(_logger, _dataPath, _publisher, _metrics, _tracer);
                _ = _eventsHandler.StartInMemoryChannelProcessor(_cts.Token);

                var notificationsConfigHandler = new NotificationsConfigHandler(_logger, _dataPath, _dispatcher);

                _trafficMetricsService = new TrafficMetricsService(_logger);
                var rateLimitService = _serviceProvider.GetService(typeof(IRateLimitService)) as IRateLimitService ?? new NullRateLimitService();
                _trafficHandler = new TrafficHandler(_logger, rateLimitService, _trafficMetricsService);

                var router = new CpanelRouter(
                    _logger,
                    authHandler,
                    statusHandler,
                    tenantHandler,
                    contractHandler,
                    wafHandler,
                    settingsHandler,
                    _eventsHandler,
                    notificationsConfigHandler,
                    _trafficHandler);

                _server = new CpanelServerProvider(_config, _logger, _metrics, async context =>
                {
                    Interlocked.Increment(ref _totalRequestsHandled);
                    _metrics.IncrementCounter("cpanel.requests.total", 1);
                    await router.HandleRequestAsync(context);
                });

                await _server.StartAsync();

                _healthTimer = new Timer(
                    CheckHealth,
                    null,
                    TimeSpan.FromSeconds(30),
                    TimeSpan.FromSeconds(30));

                _sampleEventsTask = StartSampleEventGenerator();

                _metrics.SetGauge("cpanel.server.status", 1);
                StructuredLogger.LogSystemHealth(_logger, "CPANEL", "HEALTHY", new Dictionary<string, object> { ["port"] = _config.Port, ["version"] = "1.0.0" });
                _logger.LogInformation($"[CPANEL] Service started successfully on port {_config.Port}");
                trace.SetStatus(TraceStatus.Success);
            }
            catch (Exception ex)
            {
                _metrics.SetGauge("cpanel.server.status", 0);
                StructuredLogger.LogSystemHealth(_logger, "CPANEL", "UNHEALTHY", new Dictionary<string, object> { ["error"] = ex.Message });
                _logger.LogError($"[CPANEL] Failed to start: {ex.Message}");
                trace.SetStatus(TraceStatus.Error, ex.Message);
                throw;
            }
        }

        private async Task StartSampleEventGenerator()
        {
            await Task.Delay(3000);

            var random = new Random();
            var eventTypes = new[] { EventType.System, EventType.Security, EventType.WAF, EventType.Tenant, EventType.Contract };
            var severities = new[] { NotificationSeverity.Info, NotificationSeverity.Warning, NotificationSeverity.Error };
            var stopwatch = Stopwatch.StartNew();

            while (!_cts?.IsCancellationRequested ?? false)
            {
                try
                {
                    await Task.Delay(random.Next(5000, 15000), _cts!.Token);

                    var eventType = eventTypes[random.Next(eventTypes.Length)];
                    var severity = severities[random.Next(severities.Length)];
                    var type = eventType switch
                    {
                        EventType.System => "health_check",
                        EventType.Security => "auth_attempt",
                        EventType.WAF => "violation_detected",
                        EventType.Tenant => "tenant_activity",
                        EventType.Contract => "contract_usage",
                        _ => "event"
                    };

                    var title = eventType switch
                    {
                        EventType.System => "Health Check",
                        EventType.Security => "Security Alert",
                        EventType.WAF => "WAF Violation",
                        EventType.Tenant => "Tenant Activity",
                        EventType.Contract => "Contract Update",
                        _ => "Event"
                    };

                    var message = new NotificationMessage
                    {
                        EventType = eventType,
                        Type = type,
                        Title = title,
                        Body = $"Sample {eventType} event generated at {DateTime.UtcNow:HH:mm:ss}",
                        Severity = severity,
                        TenantId = random.Next(1, 4).ToString(),
                        Metadata = new { source = "cpanel", index = random.Next(1, 1000) }
                    };

                    if (_publisher != null)
                    {
                        await _publisher.PublishAsync(message);
                    }

                    Interlocked.Increment(ref _totalEventsGenerated);
                    _metrics.IncrementCounter("cpanel.events.generated", 1, new KeyValuePair<string, object?>("event_type", eventType.ToString()));
                    _metrics.SetGauge("cpanel.events.total", Interlocked.Read(ref _totalEventsGenerated));

                    stopwatch.Stop();
                    StructuredLogger.LogPerformanceMetric(_logger, "SampleEventGeneration", stopwatch.ElapsedMilliseconds);
                    stopwatch.Restart();
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError($"[CPANEL] Error generating sample event: {ex.Message}");
                }
            }
        }

        public async Task StopAsync(CancellationToken cancellationToken)
        {
            using var trace = _tracer.StartTrace("CpanelService.Stop");

            if (_disposed) return;
            _disposed = true;

            _logger.LogInformation("[CPANEL] Stopping service...");

            _cts?.Cancel();

            if (_healthTimer != null)
            {
                await _healthTimer.DisposeAsync();
            }

            if (_sampleEventsTask != null)
            {
                try
                {
                    await _sampleEventsTask.WaitAsync(TimeSpan.FromSeconds(5));
                }
                catch (TimeoutException)
                {
                    _logger.LogWarning("[CPANEL] Sample events task stop timed out");
                }
            }

            if (_eventsHandler != null)
            {
                await _eventsHandler.StopInMemoryChannelProcessorAsync();
                _eventsHandler.Dispose();
            }

            if (_dispatcher != null)
            {
                await _dispatcher.StopAsync();
                _dispatcher.Dispose();
            }

            _trafficMetricsService?.Dispose();

            _server?.Dispose();

            _metrics.SetGauge("cpanel.server.status", 0);
            StructuredLogger.LogSystemHealth(_logger, "CPANEL", "STOPPED", new Dictionary<string, object>
            {
                ["total_events_generated"] = Interlocked.Read(ref _totalEventsGenerated),
                ["total_requests_handled"] = Interlocked.Read(ref _totalRequestsHandled)
            });

            _logger.LogInformation("[CPANEL] Service stopped");
            trace.SetStatus(TraceStatus.Success);
        }

        private void CheckHealth(object? state)
        {
            if (_server == null) return;

            var isHealthy = _server.IsRunning;
            _metrics.SetGauge("cpanel.server.healthy", isHealthy ? 1 : 0);

            if (!isHealthy)
            {
                StructuredLogger.LogSystemHealth(_logger, "CPANEL", "UNHEALTHY", new Dictionary<string, object> { ["reason"] = "Server not running" });
                _logger.LogWarning("[CPANEL] Server health check failed - not running");
            }
            else
            {
                _metrics.SetGauge("cpanel.sse.connections.active", Interlocked.Read(ref _activeSseConnections));
            }
        }

        public void IncrementSseConnections()
        {
            Interlocked.Increment(ref _activeSseConnections);
            _metrics.SetGauge("cpanel.sse.connections.active", Interlocked.Read(ref _activeSseConnections));
        }

        public void DecrementSseConnections()
        {
            Interlocked.Decrement(ref _activeSseConnections);
            _metrics.SetGauge("cpanel.sse.connections.active", Interlocked.Read(ref _activeSseConnections));
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            _cts?.Cancel();
            _cts?.Dispose();
            _healthTimer?.Dispose();

            GC.SuppressFinalize(this);
        }
    }
}
