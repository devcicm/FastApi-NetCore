using FastApi_NetCore.Core.Cpanel.Configuration;
using FastApi_NetCore.Core.Interfaces;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace FastApi_NetCore.Core.Cpanel.Handlers
{
    public class SettingsHandler
    {
        private readonly ILoggerService _logger;
        private readonly string _dataPath;
        private readonly ConcurrentDictionary<string, ChangeHistoryEntry> _changeHistory;
        private readonly ConcurrentQueue<ConfigChangeEvent> _changeEvents;
        private Dictionary<string, object> _settings;

        public SettingsHandler(ILoggerService logger, string dataPath)
        {
            _logger = logger;
            _dataPath = dataPath;
            _changeHistory = new ConcurrentDictionary<string, ChangeHistoryEntry>();
            _changeEvents = new ConcurrentQueue<ConfigChangeEvent>();
            _settings = new Dictionary<string, object>();
            LoadSettings();
            LoadChangeHistory();
        }

        private void LoadSettings()
        {
            var filePath = Path.Combine(_dataPath, "settings.json");
            if (File.Exists(filePath))
            {
                try
                {
                    var json = File.ReadAllText(filePath);
                    _settings = JsonSerializer.Deserialize<Dictionary<string, object>>(json, new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    }) ?? new Dictionary<string, object>();
                }
                catch (Exception ex)
                {
                    _logger.LogError($"[CPANEL-SETTINGS] Error loading settings: {ex.Message}");
                }
            }
        }

        private void LoadChangeHistory()
        {
            var filePath = Path.Combine(_dataPath, "change_history.json");
            if (File.Exists(filePath))
            {
                try
                {
                    var json = File.ReadAllText(filePath);
                    var history = JsonSerializer.Deserialize<List<ChangeHistoryEntry>>(json, new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    });
                    if (history != null)
                    {
                        foreach (var entry in history)
                            _changeHistory[entry.recordId] = entry;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError($"[CPANEL-SETTINGS] Error loading change history: {ex.Message}");
                }
            }
        }

        private void SaveSettings()
        {
            var filePath = Path.Combine(_dataPath, "settings.json");
            var json = JsonSerializer.Serialize(_settings, new JsonSerializerOptions
            {
                WriteIndented = true,
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            });
            File.WriteAllText(filePath, json);
        }

        private void SaveChangeHistory()
        {
            var filePath = Path.Combine(_dataPath, "change_history.json");
            var history = _changeHistory.Values
                .OrderByDescending(e => e.changedAt)
                .Take(1000)
                .ToList();
            var json = JsonSerializer.Serialize(history, new JsonSerializerOptions
            {
                WriteIndented = true,
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            });
            File.WriteAllText(filePath, json);
        }

        public async Task HandleGetAllAsync(HttpListenerContext context)
        {
            if (context.Request.HttpMethod != "GET")
            {
                await WriteJsonResponse(context.Response, 405, new { error = "Method Not Allowed" });
                return;
            }

            await WriteJsonResponse(context.Response, 200, _settings);
        }

        public async Task HandleGetSectionAsync(HttpListenerContext context, string section)
        {
            if (context.Request.HttpMethod != "GET")
            {
                await WriteJsonResponse(context.Response, 405, new { error = "Method Not Allowed" });
                return;
            }

            if (_settings.TryGetValue(section, out var value))
            {
                await WriteJsonResponse(context.Response, 200, value);
            }
            else
            {
                await WriteJsonResponse(context.Response, 404, new { error = "Section not found" });
            }
        }

        public async Task HandleUpdateSectionAsync(HttpListenerContext context, string section)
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

                var oldValue = _settings.TryGetValue(section, out var old) ? JsonSerializer.Serialize(old) : null;

                var newValue = JsonSerializer.Deserialize<Dictionary<string, object>>(body, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

                if (newValue == null)
                {
                    await WriteJsonResponse(context.Response, 400, new { error = "Invalid JSON" });
                    return;
                }

                _settings[section] = newValue;
                SaveSettings();

                var changeId = Guid.NewGuid().ToString("N")[..12];
                var changeEntry = new ChangeHistoryEntry
                {
                    recordId = changeId,
                    key = section,
                    oldValue = oldValue,
                    newValue = body,
                    changedBy = "admin",
                    changedAt = DateTime.UtcNow,
                    reason = "Manual update via CPanel"
                };
                _changeHistory[changeId] = changeEntry;
                SaveChangeHistory();

                _changeEvents.Enqueue(new ConfigChangeEvent
                {
                    Section = section,
                    ChangeId = changeId,
                    Timestamp = DateTime.UtcNow
                });

                _logger.LogInformation($"[CPANEL-SETTINGS] Updated section: {section}, changeId: {changeId}");

                await WriteJsonResponse(context.Response, 200, new
                {
                    success = true,
                    changeId,
                    section
                });
            }
            catch (Exception ex)
            {
                _logger.LogError($"[CPANEL-SETTINGS] Update error: {ex.Message}");
                await WriteJsonResponse(context.Response, 500, new { error = "Internal server error" });
            }
        }

        public async Task HandleGetHistoryAsync(HttpListenerContext context)
        {
            if (context.Request.HttpMethod != "GET")
            {
                await WriteJsonResponse(context.Response, 405, new { error = "Method Not Allowed" });
                return;
            }

            var section = context.Request.QueryString["section"];
            var limit = 50;
            var limitStr = context.Request.QueryString["limit"];
            if (int.TryParse(limitStr, out var parsedLimit))
                limit = Math.Min(parsedLimit, 500);

            var query = _changeHistory.Values.AsEnumerable();
            if (!string.IsNullOrEmpty(section))
                query = query.Where(e => e.key == section);

            var history = query
                .OrderByDescending(e => e.changedAt)
                .Take(limit)
                .ToList();

            await WriteJsonResponse(context.Response, 200, new { records = history });
        }

        public async Task HandleGetChangeAsync(HttpListenerContext context, string changeId)
        {
            if (context.Request.HttpMethod != "GET")
            {
                await WriteJsonResponse(context.Response, 405, new { error = "Method Not Allowed" });
                return;
            }

            if (_changeHistory.TryGetValue(changeId, out var entry))
            {
                await WriteJsonResponse(context.Response, 200, entry);
            }
            else
            {
                await WriteJsonResponse(context.Response, 404, new { error = "Change not found" });
            }
        }

        public async Task HandleRollbackAsync(HttpListenerContext context, string changeId)
        {
            if (context.Request.HttpMethod != "POST")
            {
                await WriteJsonResponse(context.Response, 405, new { error = "Method Not Allowed" });
                return;
            }

            if (!_changeHistory.TryGetValue(changeId, out var entry))
            {
                await WriteJsonResponse(context.Response, 404, new { error = "Change not found" });
                return;
            }

            try
            {
                var currentValue = _settings.TryGetValue(entry.key, out var curr)
                    ? JsonSerializer.Serialize(curr) : null;

                if (!string.IsNullOrEmpty(entry.oldValue))
                {
                    var oldObj = JsonSerializer.Deserialize<Dictionary<string, object>>(entry.oldValue);
                    if (oldObj != null)
                    {
                        _settings[entry.key] = oldObj;
                        SaveSettings();
                    }
                }
                else
                {
                    _settings.Remove(entry.key);
                    SaveSettings();
                }

                var rollbackId = Guid.NewGuid().ToString("N")[..12];
                var rollbackEntry = new ChangeHistoryEntry
                {
                    recordId = rollbackId,
                    key = entry.key,
                    oldValue = currentValue,
                    newValue = entry.oldValue,
                    changedBy = "system",
                    changedAt = DateTime.UtcNow,
                    reason = $"Rollback of change {changeId}"
                };
                _changeHistory[rollbackId] = rollbackEntry;
                SaveChangeHistory();

                _changeEvents.Enqueue(new ConfigChangeEvent
                {
                    Section = entry.key,
                    ChangeId = rollbackId,
                    Timestamp = DateTime.UtcNow,
                    IsRollback = true,
                    OriginalChangeId = changeId
                });

                _logger.LogInformation($"[CPANEL-SETTINGS] Rolled back section {entry.key} to change {changeId}, new changeId: {rollbackId}");

                await WriteJsonResponse(context.Response, 200, new
                {
                    success = true,
                    rollbackId,
                    originalChangeId = changeId
                });
            }
            catch (Exception ex)
            {
                _logger.LogError($"[CPANEL-SETTINGS] Rollback error: {ex.Message}");
                await WriteJsonResponse(context.Response, 500, new { error = "Rollback failed" });
            }
        }

        public async Task HandleGetFeaturesAsync(HttpListenerContext context)
        {
            if (context.Request.HttpMethod != "GET")
            {
                await WriteJsonResponse(context.Response, 405, new { error = "Method Not Allowed" });
                return;
            }

            var featuresList = new[]
            {
                new { name = "hotReload", isEnabled = true, description = "Hot reload configuration on file changes" },
                new { name = "wafEnabled", isEnabled = true, description = "Web Application Firewall" },
                new { name = "rateLimiting", isEnabled = true, description = "Per-tenant rate limiting" },
                new { name = "contractEnforcement", isEnabled = true, description = "Enforce contract limits" },
                new { name = "notifications", isEnabled = true, description = "Notification system" },
                new { name = "changeHistory", isEnabled = true, description = "Track all configuration changes" },
                new { name = "multiTenant", isEnabled = true, description = "Multi-tenant support" }
            };

            await WriteJsonResponse(context.Response, 200, new { features = featuresList });
        }

        public ConfigChangeEvent? DequeueChangeEvent()
        {
            _changeEvents.TryDequeue(out var evt);
            return evt;
        }

        public async Task HandleResetSectionAsync(HttpListenerContext context, string section)
        {
            if (context.Request.HttpMethod != "POST")
            {
                await WriteJsonResponse(context.Response, 405, new { error = "Method Not Allowed" });
                return;
            }

            var defaultValues = GetDefaultSectionValues(section);
            if (defaultValues == null)
            {
                await WriteJsonResponse(context.Response, 404, new { error = "Section not found or cannot be reset" });
                return;
            }

            var oldValue = _settings.TryGetValue(section, out var old) ? JsonSerializer.Serialize(old) : null;

            _settings[section] = defaultValues;
            SaveSettings();

            var changeId = Guid.NewGuid().ToString("N")[..12];
            var changeEntry = new ChangeHistoryEntry
            {
                recordId = changeId,
                key = section,
                oldValue = oldValue,
                newValue = JsonSerializer.Serialize(defaultValues),
                changedBy = "admin",
                changedAt = DateTime.UtcNow,
                reason = "Reset to defaults via CPanel"
            };
            _changeHistory[changeId] = changeEntry;
            SaveChangeHistory();

            _changeEvents.Enqueue(new ConfigChangeEvent
            {
                Section = section,
                ChangeId = changeId,
                Timestamp = DateTime.UtcNow
            });

            _logger.LogInformation($"[CPANEL-SETTINGS] Reset section {section} to defaults, changeId: {changeId}");

            await WriteJsonResponse(context.Response, 200, new
            {
                success = true,
                changeId,
                section,
                message = $"Section '{section}' reset to defaults"
            });
        }

        private object? GetDefaultSectionValues(string section)
        {
            return section.ToLowerInvariant() switch
            {
                "general" => new { theme = "light", language = "en", timezone = "UTC", maxLoginAttempts = 5, sessionTimeout = 3600 },
                "security" => new { requireMfa = false, passwordMinLength = 8, passwordRequireSpecialChar = true, ipWhitelist = new string[0], apiKeyRotationDays = 90 },
                "notifications" => new { emailEnabled = true, slackEnabled = false, webhookEnabled = true, pushEnabled = false, smtpHost = "smtp.example.com", smtpPort = 587 },
                "logging" => new { level = "Information", maxFileSizeMB = 100, retentionDays = 30, logToConsole = true, logToFile = true },
                "performance" => new { enableCaching = true, cacheTtlSeconds = 300, maxConcurrentRequests = 1000, requestTimeoutSeconds = 30 },
                "api" => new { rateLimitEnabled = true, rateLimitRequests = 100, rateLimitWindowSeconds = 60, maxPayloadSizeMB = 10 },
                _ => null
            };
        }

        public async Task HandleToggleFeatureAsync(HttpListenerContext context, string featureId)
        {
            if (context.Request.HttpMethod != "PUT")
            {
                await WriteJsonResponse(context.Response, 405, new { error = "Method Not Allowed" });
                return;
            }

            var featureConfig = GetFeatureConfig(featureId);
            if (featureConfig == null)
            {
                await WriteJsonResponse(context.Response, 404, new { error = "Feature not found" });
                return;
            }

            try
            {
                using var reader = new StreamReader(context.Request.InputStream);
                var body = await reader.ReadToEndAsync();
                var request = JsonSerializer.Deserialize<ToggleFeatureRequest>(body, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

                var features = GetFeaturesDictionary();
                if (features.TryGetValue(featureId, out var feature) && feature is FeatureStatus featureStatus)
                {
                    if (request.IsEnabled.HasValue)
                    {
                        featureStatus.Enabled = request.IsEnabled.Value;
                    }
                    else
                    {
                        featureStatus.Enabled = !featureStatus.Enabled;
                    }

                    _logger.LogInformation($"[CPANEL-SETTINGS] Feature {featureId} toggled to {featureStatus.Enabled}");

                    await WriteJsonResponse(context.Response, 200, new { success = true, featureId, isEnabled = featureStatus.Enabled });
                }
                else
                {
                    await WriteJsonResponse(context.Response, 404, new { error = "Feature not found in configuration" });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError($"[CPANEL-SETTINGS] Toggle feature error: {ex.Message}");
                await WriteJsonResponse(context.Response, 500, new { error = "Internal server error" });
            }
        }

        private Dictionary<string, object> GetFeaturesDictionary()
        {
            return new Dictionary<string, object>
            {
                ["hotReload"] = new FeatureStatus { Enabled = true, Description = "Hot reload configuration on file changes" },
                ["wafEnabled"] = new FeatureStatus { Enabled = true, Description = "Web Application Firewall" },
                ["rateLimiting"] = new FeatureStatus { Enabled = true, Description = "Per-tenant rate limiting" },
                ["contractEnforcement"] = new FeatureStatus { Enabled = true, Description = "Enforce contract limits" },
                ["notifications"] = new FeatureStatus { Enabled = true, Description = "Notification system" },
                ["changeHistory"] = new FeatureStatus { Enabled = true, Description = "Track all configuration changes" },
                ["multiTenant"] = new FeatureStatus { Enabled = true, Description = "Multi-tenant support" }
            };
        }

        private object? GetFeatureConfig(string featureId)
        {
            var features = GetFeaturesDictionary();
            return features.TryGetValue(featureId, out var feature) ? feature : null;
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
    }

    public class ChangeHistoryEntry
    {
        public string recordId { get; set; } = string.Empty;
        public string key { get; set; } = string.Empty;
        public string? oldValue { get; set; }
        public string? newValue { get; set; }
        public string changedBy { get; set; } = string.Empty;
        public DateTime changedAt { get; set; }
        public string? reason { get; set; }
    }

    public class ConfigChangeEvent
    {
        public string Section { get; set; } = string.Empty;
        public string ChangeId { get; set; } = string.Empty;
        public DateTime Timestamp { get; set; }
        public bool IsRollback { get; set; }
        public string? OriginalChangeId { get; set; }
    }

    public class FeatureStatus
    {
        public bool Enabled { get; set; } = true;
        public string Description { get; set; } = string.Empty;
    }

    public class ToggleFeatureRequest
    {
        public bool? IsEnabled { get; set; }
    }
}
