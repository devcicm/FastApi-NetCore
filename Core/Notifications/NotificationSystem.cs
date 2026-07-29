using FastApi_NetCore.Core.Interfaces;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace FastApi_NetCore.Core.Notifications
{
    public enum EventType
    {
        System,
        Security,
        WAF,
        Tenant,
        Contract,
        API,
        Performance,
        Audit
    }

    public enum NotificationSeverity
    {
        Debug = 0,
        Info = 1,
        Warning = 2,
        Error = 3,
        Critical = 4
    }

    public interface INotificationChannel
    {
        string ChannelName { get; }
        Task SendAsync(NotificationMessage message, CancellationToken ct = default);
        bool CanHandle(NotificationMessage message);
    }

    public interface IConfigurableChannel : INotificationChannel
    {
        void Configure(ChannelConfig config);
        ChannelConfig GetConfig();
    }

    public class NotificationMessage
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public EventType EventType { get; set; } = EventType.System;
        public string Type { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Body { get; set; } = string.Empty;
        public NotificationSeverity Severity { get; set; } = NotificationSeverity.Info;
        public DateTime Timestamp { get; set; } = DateTime.UtcNow;
        public string? TenantId { get; set; }
        public string? ContractId { get; set; }
        public object? Metadata { get; set; }
    }

    public class ChannelConfig
    {
        public bool Enabled { get; set; } = true;
        public NotificationSeverity MinSeverity { get; set; } = NotificationSeverity.Info;
        public List<EventType> EventTypes { get; set; } = new();
        public Dictionary<string, string> ExtraSettings { get; set; } = new();
    }

    public class NotificationChannelConfig
    {
        public ChannelConfig Console { get; set; } = new();
        public ChannelConfig SSE { get; set; } = new();
        public ChannelConfig Webhook { get; set; } = new();
        public ChannelConfig Email { get; set; } = new();
        public ChannelConfig InMemory { get; set; } = new();
    }

    public class NotificationPublisher
    {
        private readonly Channel<NotificationMessage> _channel;
        private readonly ILoggerService _logger;

        public NotificationPublisher(ILoggerService logger, int capacity = 1000)
        {
            _logger = logger;
            var options = new BoundedChannelOptions(capacity)
            {
                FullMode = BoundedChannelFullMode.Wait
            };
            _channel = Channel.CreateBounded<NotificationMessage>(options);
        }

        public async Task PublishAsync(NotificationMessage message, CancellationToken ct = default)
        {
            await _channel.Writer.WriteAsync(message, ct);
            _logger.LogDebug($"[NOTIFICATION] Published: {message.EventType}/{message.Type} - {message.Title}");
        }

        public async Task PublishAsync(EventType eventType, string type, string title, string body,
            NotificationSeverity severity = NotificationSeverity.Info, string? tenantId = null,
            string? contractId = null, object? metadata = null)
        {
            var message = new NotificationMessage
            {
                EventType = eventType,
                Type = type,
                Title = title,
                Body = body,
                Severity = severity,
                TenantId = tenantId,
                ContractId = contractId,
                Metadata = metadata
            };
            await PublishAsync(message);
        }

        public async Task<NotificationMessage?> ReadAsync(CancellationToken ct = default)
        {
            return await _channel.Reader.ReadAsync(ct);
        }

        public ChannelReader<NotificationMessage> Reader => _channel.Reader;
    }

    public class NotificationDispatcher : IDisposable
    {
        private readonly NotificationPublisher _publisher;
        private readonly List<IConfigurableChannel> _channels;
        private readonly ILoggerService _logger;
        private CancellationTokenSource? _cts;
        private bool _isRunning;
        private Task? _dispatchTask;
        private bool _disposed;

        public NotificationDispatcher(NotificationPublisher publisher, ILoggerService logger)
        {
            _publisher = publisher;
            _channels = new List<IConfigurableChannel>();
            _logger = logger;
            _cts = new CancellationTokenSource();
            _isRunning = false;
        }

        public void AddChannel(IConfigurableChannel channel)
        {
            _channels.Add(channel);
        }

        public void RemoveChannel(string channelName)
        {
            _channels.RemoveAll(c => c.ChannelName == channelName);
        }

        public IReadOnlyList<IConfigurableChannel> GetChannels()
        {
            return _channels.AsReadOnly();
        }

        public void Start()
        {
            if (_isRunning || _disposed) return;

            lock (_channels)
            {
                if (_isRunning) return;
                _isRunning = true;
                _cts ??= new CancellationTokenSource();
                _dispatchTask = Task.Run(() => DispatchLoop(_cts.Token));
                _logger.LogInformation("[NOTIFICATION] Dispatcher started");
            }
        }

        public async Task StopAsync()
        {
            if (!_isRunning || _disposed) return;

            lock (_channels)
            {
                if (!_isRunning) return;
                _isRunning = false;
                _cts?.Cancel();
                _logger.LogInformation("[NOTIFICATION] Dispatcher stopping...");
            }

            if (_dispatchTask != null)
            {
                try
                {
                    await _dispatchTask.WaitAsync(TimeSpan.FromSeconds(5));
                }
                catch (TimeoutException)
                {
                    _logger.LogWarning("[NOTIFICATION] Dispatcher stop timed out");
                }
                catch (Exception ex)
                {
                    _logger.LogError($"[NOTIFICATION] Dispatcher stop error: {ex.Message}");
                }
            }

            _logger.LogInformation("[NOTIFICATION] Dispatcher stopped");
        }

        public void Stop()
        {
            StopAsync().GetAwaiter().GetResult();
        }

        private async Task DispatchLoop(CancellationToken ct)
        {
            try
            {
                await foreach (var message in _publisher.Reader.ReadAllAsync(ct))
                {
                    var channelsSnapshot = _channels.ToList();
                    foreach (var channel in channelsSnapshot)
                    {
                        if (channel.CanHandle(message))
                        {
                            try
                            {
                                await channel.SendAsync(message, ct);
                            }
                            catch (Exception ex)
                            {
                                _logger.LogError($"[NOTIFICATION] Channel {channel.ChannelName} failed: {ex.Message}");
                            }
                        }
                    }
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                _logger.LogError($"[NOTIFICATION] Dispatch loop error: {ex.Message}");
            }
            finally
            {
                _isRunning = false;
            }
        }

        public NotificationPublisher Publisher => _publisher;

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            Stop();

            if (_cts != null)
            {
                _cts.Cancel();
                _cts.Dispose();
                _cts = null;
            }

            foreach (var channel in _channels)
            {
                if (channel is IDisposable disposable)
                {
                    disposable.Dispose();
                }
            }

            GC.SuppressFinalize(this);
        }
    }

    public class InMemoryNotificationChannel : IConfigurableChannel
    {
        private readonly Channel<NotificationMessage> _storage;
        private readonly int _maxMessages;
        private ChannelConfig _config;

        public string ChannelName => "inmemory";

        public InMemoryNotificationChannel(int maxMessages = 10000)
        {
            _maxMessages = maxMessages;
            _config = new ChannelConfig();
            _storage = Channel.CreateBounded<NotificationMessage>(new BoundedChannelOptions(maxMessages)
            {
                FullMode = BoundedChannelFullMode.DropOldest
            });
        }

        public async Task SendAsync(NotificationMessage message, CancellationToken ct = default)
        {
            await _storage.Writer.WriteAsync(message, ct);
        }

        public bool CanHandle(NotificationMessage message)
        {
            if (!_config.Enabled) return false;
            if (message.Severity < _config.MinSeverity) return false;
            if (_config.EventTypes.Count > 0 && !_config.EventTypes.Contains(message.EventType))
                return false;
            return true;
        }

        public void Configure(ChannelConfig config)
        {
            _config = config;
        }

        public ChannelConfig GetConfig()
        {
            return _config;
        }

        public ChannelReader<NotificationMessage> Reader => _storage.Reader;

        public async Task<NotificationMessage?> ReadAsync(CancellationToken ct = default)
        {
            return await _storage.Reader.ReadAsync(ct);
        }
    }

    public class ConsoleNotificationChannel : IConfigurableChannel
    {
        private readonly ILoggerService _logger;
        private ChannelConfig _config;

        public string ChannelName => "console";

        public ConsoleNotificationChannel(ILoggerService logger)
        {
            _logger = logger;
            _config = new ChannelConfig { Enabled = true, MinSeverity = NotificationSeverity.Warning };
        }

        public Task SendAsync(NotificationMessage message, CancellationToken ct = default)
        {
            var severityIcon = message.Severity switch
            {
                NotificationSeverity.Debug => "[DEBUG]",
                NotificationSeverity.Info => "[INFO]",
                NotificationSeverity.Warning => "[WARN]",
                NotificationSeverity.Error => "[ERROR]",
                NotificationSeverity.Critical => "[CRIT]",
                _ => "[????]"
            };

            var eventTypeIcon = message.EventType switch
            {
                EventType.System => "[SYS]",
                EventType.Security => "[SEC]",
                EventType.WAF => "[WAF]",
                EventType.Tenant => "[TEN]",
                EventType.Contract => "[CON]",
                EventType.API => "[API]",
                EventType.Performance => "[PERF]",
                EventType.Audit => "[AUD]",
                _ => "[???]"
            };

            var logMessage = $"[NOTIFICATION] {eventTypeIcon} {severityIcon} {message.Title}: {message.Body}";

            if (message.Severity >= NotificationSeverity.Error)
                _logger.LogError(logMessage);
            else if (message.Severity >= NotificationSeverity.Warning)
                _logger.LogWarning(logMessage);
            else if (message.Severity == NotificationSeverity.Debug)
                _logger.LogDebug(logMessage);
            else
                _logger.LogInformation(logMessage);

            return Task.CompletedTask;
        }

        public bool CanHandle(NotificationMessage message)
        {
            if (!_config.Enabled) return false;
            if (message.Severity < _config.MinSeverity) return false;
            if (_config.EventTypes.Count > 0 && !_config.EventTypes.Contains(message.EventType))
                return false;
            return true;
        }

        public void Configure(ChannelConfig config)
        {
            _config = config;
        }

        public ChannelConfig GetConfig()
        {
            return _config;
        }
    }

    public class WebhookNotificationChannel : IConfigurableChannel, IDisposable
    {
        private readonly ILoggerService _logger;
        private readonly HttpClient _httpClient;
        private ChannelConfig _config;
        private string _webhookUrl = string.Empty;
        private bool _disposed;

        public string ChannelName => "webhook";

        public WebhookNotificationChannel(ILoggerService logger, string? webhookUrl = null)
        {
            _logger = logger;
            _httpClient = new HttpClient();
            _httpClient.Timeout = TimeSpan.FromSeconds(10);
            _webhookUrl = webhookUrl ?? "http://localhost:9000/webhook";
            _config = new ChannelConfig { Enabled = false, MinSeverity = NotificationSeverity.Error };
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _httpClient.Dispose();
        }

        public async Task SendAsync(NotificationMessage message, CancellationToken ct = default)
        {
            if (string.IsNullOrEmpty(_webhookUrl)) return;

            try
            {
                var payload = new
                {
                    id = message.Id,
                    eventType = message.EventType.ToString().ToLower(),
                    type = message.Type,
                    title = message.Title,
                    body = message.Body,
                    severity = message.Severity.ToString(),
                    timestamp = message.Timestamp,
                    tenantId = message.TenantId,
                    metadata = message.Metadata
                };

                var json = System.Text.Json.JsonSerializer.Serialize(payload);
                var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");
                var response = await _httpClient.PostAsync(_webhookUrl, content, ct);

                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning($"[NOTIFICATION] Webhook returned {response.StatusCode}");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError($"[NOTIFICATION] Webhook failed: {ex.Message}");
            }
        }

        public bool CanHandle(NotificationMessage message)
        {
            if (!_config.Enabled) return false;
            if (message.Severity < _config.MinSeverity) return false;
            if (_config.EventTypes.Count > 0 && !_config.EventTypes.Contains(message.EventType))
                return false;
            return true;
        }

        public void Configure(ChannelConfig config)
        {
            _config = config;
            if (config.ExtraSettings.TryGetValue("Url", out var url))
            {
                _webhookUrl = url;
            }
        }

        public ChannelConfig GetConfig()
        {
            var config = _config;
            config.ExtraSettings["Url"] = _webhookUrl;
            return config;
        }
    }

    public class EmailNotificationChannel : IConfigurableChannel
    {
        private readonly ILoggerService _logger;
        private ChannelConfig _config;
        private string _smtpHost = string.Empty;
        private int _smtpPort = 587;
        private string _fromAddress = string.Empty;
        private List<string> _toAddresses = new();

        public string ChannelName => "email";

        public EmailNotificationChannel(ILoggerService logger)
        {
            _logger = logger;
            _config = new ChannelConfig { Enabled = false, MinSeverity = NotificationSeverity.Critical };
        }

        public async Task SendAsync(NotificationMessage message, CancellationToken ct = default)
        {
            if (message.Severity < NotificationSeverity.Critical)
                return;

            try
            {
                _logger.LogInformation($"[NOTIFICATION] Email notification: {message.Title} to {string.Join(", ", _toAddresses)}");
                await Task.CompletedTask;
            }
            catch (Exception ex)
            {
                _logger.LogError($"[NOTIFICATION] Email failed: {ex.Message}");
            }
        }

        public bool CanHandle(NotificationMessage message)
        {
            if (!_config.Enabled) return false;
            if (message.Severity < _config.MinSeverity) return false;
            if (_config.EventTypes.Count > 0 && !_config.EventTypes.Contains(message.EventType))
                return false;
            return true;
        }

        public void Configure(ChannelConfig config)
        {
            _config = config;
            if (config.ExtraSettings.TryGetValue("SmtpHost", out var host))
                _smtpHost = host;
            if (config.ExtraSettings.TryGetValue("SmtpPort", out var portStr) && int.TryParse(portStr, out var port))
                _smtpPort = port;
            if (config.ExtraSettings.TryGetValue("From", out var from))
                _fromAddress = from;
            if (config.ExtraSettings.TryGetValue("To", out var to))
                _toAddresses = new List<string>(to.Split(','));
        }

        public ChannelConfig GetConfig()
        {
            var config = _config;
            config.ExtraSettings["SmtpHost"] = _smtpHost;
            config.ExtraSettings["SmtpPort"] = _smtpPort.ToString();
            config.ExtraSettings["From"] = _fromAddress;
            config.ExtraSettings["To"] = string.Join(",", _toAddresses);
            return config;
        }
    }
}
