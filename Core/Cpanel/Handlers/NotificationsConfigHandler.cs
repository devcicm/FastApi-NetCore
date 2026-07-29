using FastApi_NetCore.Core.Cpanel.Configuration;
using FastApi_NetCore.Core.Interfaces;
using FastApi_NetCore.Core.Notifications;
using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace FastApi_NetCore.Core.Cpanel.Handlers
{
    public class NotificationsConfigHandler
    {
        private readonly ILoggerService _logger;
        private readonly string _dataPath;
        private readonly NotificationDispatcher _dispatcher;
        private NotificationChannelConfig _config;

        public NotificationsConfigHandler(ILoggerService logger, string dataPath, NotificationDispatcher dispatcher)
        {
            _logger = logger;
            _dataPath = dataPath;
            _dispatcher = dispatcher;
            _config = new NotificationChannelConfig();
            LoadConfig();
        }

        private void LoadConfig()
        {
            var filePath = Path.Combine(_dataPath, "notification_config.json");
            if (File.Exists(filePath))
            {
                try
                {
                    var json = File.ReadAllText(filePath);
                    _config = JsonSerializer.Deserialize<NotificationChannelConfig>(json, new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    }) ?? new NotificationChannelConfig();
                }
                catch (Exception ex)
                {
                    _logger.LogError($"[NOTIF-CONFIG] Error loading config: {ex.Message}");
                }
            }
        }

        private void SaveConfig()
        {
            var filePath = Path.Combine(_dataPath, "notification_config.json");
            var json = JsonSerializer.Serialize(_config, new JsonSerializerOptions
            {
                WriteIndented = true,
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            });
            File.WriteAllText(filePath, json);
        }

        public async Task HandleGetConfigAsync(HttpListenerContext context)
        {
            if (context.Request.HttpMethod != "GET")
            {
                await WriteJsonResponse(context.Response, 405, new { error = "Method Not Allowed" });
                return;
            }

            var response = new
            {
                channels = new
                {
                    console = new
                    {
                        enabled = _config.Console.Enabled,
                        minSeverity = _config.Console.MinSeverity.ToString(),
                        eventTypes = _config.Console.EventTypes.Select(e => e.ToString().ToLower()).ToList()
                    },
                    sse = new
                    {
                        enabled = _config.SSE.Enabled,
                        minSeverity = _config.SSE.MinSeverity.ToString(),
                        eventTypes = _config.SSE.EventTypes.Select(e => e.ToString().ToLower()).ToList()
                    },
                    webhook = new
                    {
                        enabled = _config.Webhook.Enabled,
                        minSeverity = _config.Webhook.MinSeverity.ToString(),
                        eventTypes = _config.Webhook.EventTypes.Select(e => e.ToString().ToLower()).ToList(),
                        url = _config.Webhook.ExtraSettings.GetValueOrDefault("Url", "")
                    },
                    email = new
                    {
                        enabled = _config.Email.Enabled,
                        minSeverity = _config.Email.MinSeverity.ToString(),
                        eventTypes = _config.Email.EventTypes.Select(e => e.ToString().ToLower()).ToList(),
                        smtpHost = _config.Email.ExtraSettings.GetValueOrDefault("SmtpHost", ""),
                        smtpPort = _config.Email.ExtraSettings.GetValueOrDefault("SmtpPort", "587"),
                        from = _config.Email.ExtraSettings.GetValueOrDefault("From", ""),
                        to = _config.Email.ExtraSettings.GetValueOrDefault("To", "")
                    },
                    inmemory = new
                    {
                        enabled = _config.InMemory.Enabled,
                        minSeverity = _config.InMemory.MinSeverity.ToString(),
                        eventTypes = _config.InMemory.EventTypes.Select(e => e.ToString().ToLower()).ToList()
                    }
                }
            };

            await WriteJsonResponse(context.Response, 200, response);
        }

        public async Task HandleUpdateConfigAsync(HttpListenerContext context)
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
                var request = JsonSerializer.Deserialize<UpdateNotificationConfigRequest>(body, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

                if (request == null)
                {
                    await WriteJsonResponse(context.Response, 400, new { error = "Invalid request body" });
                    return;
                }

                if (request.Console != null)
                {
                    _config.Console = MergeChannelConfig(_config.Console, request.Console);
                }
                if (request.SSE != null)
                {
                    _config.SSE = MergeChannelConfig(_config.SSE, request.SSE);
                }
                if (request.Webhook != null)
                {
                    _config.Webhook = MergeChannelConfig(_config.Webhook, request.Webhook);
                }
                if (request.Email != null)
                {
                    _config.Email = MergeChannelConfig(_config.Email, request.Email);
                }
                if (request.InMemory != null)
                {
                    _config.InMemory = MergeChannelConfig(_config.InMemory, request.InMemory);
                }

                SaveConfig();
                ApplyConfiguration();

                _logger.LogInformation("[NOTIF-CONFIG] Configuration updated");

                await WriteJsonResponse(context.Response, 200, new { success = true });
            }
            catch (Exception ex)
            {
                _logger.LogError($"[NOTIF-CONFIG] Update error: {ex.Message}");
                await WriteJsonResponse(context.Response, 500, new { error = "Internal server error" });
            }
        }

        private ChannelConfig MergeChannelConfig(ChannelConfig existing, UpdateChannelConfigRequest update)
        {
            var result = new ChannelConfig
            {
                Enabled = update.Enabled ?? existing.Enabled,
                MinSeverity = update.MinSeverity ?? existing.MinSeverity,
                EventTypes = update.EventTypes?.Select(e =>
                {
                    if (Enum.TryParse<EventType>(e, true, out var evt))
                        return evt;
                    return EventType.System;
                }).ToList() ?? existing.EventTypes,
                ExtraSettings = existing.ExtraSettings
            };

            if (update.ExtraSettings != null)
            {
                foreach (var kvp in update.ExtraSettings)
                {
                    result.ExtraSettings[kvp.Key] = kvp.Value;
                }
            }

            return result;
        }

        public void ApplyConfiguration()
        {
            foreach (var channel in _dispatcher.GetChannels())
            {
                ChannelConfig config = channel.ChannelName switch
                {
                    "console" => _config.Console,
                    "sse" => _config.SSE,
                    "webhook" => _config.Webhook,
                    "email" => _config.Email,
                    "inmemory" => _config.InMemory,
                    _ => new ChannelConfig()
                };

                channel.Configure(config);
            }
        }

        public NotificationChannelConfig GetConfig() => _config;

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
    }

    public class UpdateNotificationConfigRequest
    {
        public UpdateChannelConfigRequest? Console { get; set; }
        public UpdateChannelConfigRequest? SSE { get; set; }
        public UpdateChannelConfigRequest? Webhook { get; set; }
        public UpdateChannelConfigRequest? Email { get; set; }
        public UpdateChannelConfigRequest? InMemory { get; set; }
    }

    public class UpdateChannelConfigRequest
    {
        public bool? Enabled { get; set; }
        public NotificationSeverity? MinSeverity { get; set; }
        public List<string>? EventTypes { get; set; }
        public Dictionary<string, string>? ExtraSettings { get; set; }
    }
}
