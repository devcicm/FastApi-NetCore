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
    public class WafHandler
    {
        private readonly ILoggerService _logger;
        private readonly string _dataPath;
        private readonly ConcurrentDictionary<string, BlockedIpInfo> _blockedIps;
        private readonly ConcurrentDictionary<string, WafRule> _wafRules;
        private WafConfig _config;

        public WafHandler(ILoggerService logger, string dataPath)
        {
            _logger = logger;
            _dataPath = dataPath;
            _blockedIps = new ConcurrentDictionary<string, BlockedIpInfo>();
            _wafRules = new ConcurrentDictionary<string, WafRule>();
            _config = new WafConfig();
            LoadConfig();
            LoadBlockedIps();
            LoadWafRules();
        }

        private void LoadConfig()
        {
            var filePath = Path.Combine(_dataPath, "waf_config.json");
            if (File.Exists(filePath))
            {
                try
                {
                    var json = File.ReadAllText(filePath);
                    _config = JsonSerializer.Deserialize<WafConfig>(json, new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    }) ?? new WafConfig();
                }
                catch (Exception ex)
                {
                    _logger.LogError($"[CPANEL-WAF] Error loading config: {ex.Message}");
                }
            }
        }

        private void LoadBlockedIps()
        {
            var filePath = Path.Combine(_dataPath, "waf_blocked_ips.json");
            if (File.Exists(filePath))
            {
                try
                {
                    var json = File.ReadAllText(filePath);
                    var blockedList = JsonSerializer.Deserialize<List<BlockedIpInfo>>(json, new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    });
                    if (blockedList != null)
                    {
                        foreach (var ip in blockedList)
                        {
                            _blockedIps[ip.Ip] = ip;
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError($"[CPANEL-WAF] Error loading blocked IPs: {ex.Message}");
                }
            }
        }

        private void LoadWafRules()
        {
            var defaultRules = new List<WafRule>
            {
                new WafRule { Id = "sql_injection", Name = "SQL Injection Detection", Description = "Blocks requests with SQL injection patterns", Category = "Injection", IsEnabled = true, Severity = "Critical" },
                new WafRule { Id = "xss", Name = "Cross-Site Scripting Detection", Description = "Blocks XSS attack patterns", Category = "XSS", IsEnabled = true, Severity = "High" },
                new WafRule { Id = "path_traversal", Name = "Path Traversal Detection", Description = "Blocks path traversal attempts", Category = "Traversal", IsEnabled = true, Severity = "Medium" },
                new WafRule { Id = "invalid_json", Name = "Invalid JSON Blocking", Description = "Blocks malformed JSON requests", Category = "Format", IsEnabled = false, Severity = "Low" },
                new WafRule { Id = "size_limit", Name = "Request Size Limit", Description = "Blocks oversized requests", Category = "Size", IsEnabled = true, Severity = "Medium" },
                new WafRule { Id = "rate_limit", Name = "Rate Limiting", Description = "Enforces per-IP rate limits", Category = "Rate", IsEnabled = true, Severity = "Medium" },
                new WafRule { Id = "header_injection", Name = "Header Injection Detection", Description = "Blocks header injection attempts", Category = "Injection", IsEnabled = true, Severity = "High" },
                new WafRule { Id = "cmd_injection", Name = "Command Injection Detection", Description = "Blocks OS command injection", Category = "Injection", IsEnabled = true, Severity = "Critical" }
            };

            foreach (var rule in defaultRules)
            {
                _wafRules[rule.Id] = rule;
            }
        }

        private void SaveConfig()
        {
            var filePath = Path.Combine(_dataPath, "waf_config.json");
            var json = JsonSerializer.Serialize(_config, new JsonSerializerOptions
            {
                WriteIndented = true,
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            });
            File.WriteAllText(filePath, json);
        }

        private void SaveBlockedIps()
        {
            var filePath = Path.Combine(_dataPath, "waf_blocked_ips.json");
            var blockedList = _blockedIps.Values.ToList();
            var json = JsonSerializer.Serialize(blockedList, new JsonSerializerOptions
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

            await WriteJsonResponse(context.Response, 200, _config);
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
                var request = JsonSerializer.Deserialize<UpdateWafConfigRequest>(body, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

                if (request.IsEnabled.HasValue)
                    _config.IsEnabled = request.IsEnabled.Value;
                if (request.BlockSqlInjection.HasValue)
                    _config.BlockSqlInjection = request.BlockSqlInjection.Value;
                if (request.BlockXss.HasValue)
                    _config.BlockXss = request.BlockXss.Value;
                if (request.BlockPathTraversal.HasValue)
                    _config.BlockPathTraversal = request.BlockPathTraversal.Value;
                if (request.BlockInvalidJson.HasValue)
                    _config.BlockInvalidJson = request.BlockInvalidJson.Value;
                if (request.MaxRequestSize.HasValue)
                    _config.MaxRequestSize = request.MaxRequestSize.Value;
                if (request.RateLimitPerMinute.HasValue)
                    _config.RateLimitPerMinute = request.RateLimitPerMinute.Value;

                SaveConfig();
                _logger.LogInformation("[CPANEL-WAF] Config updated");

                await WriteJsonResponse(context.Response, 200, _config);
            }
            catch (Exception ex)
            {
                _logger.LogError($"[CPANEL-WAF] Config update error: {ex.Message}");
                await WriteJsonResponse(context.Response, 500, new { error = "Internal server error" });
            }
        }

        public async Task HandleGetStatsAsync(HttpListenerContext context)
        {
            if (context.Request.HttpMethod != "GET")
            {
                await WriteJsonResponse(context.Response, 405, new { error = "Method Not Allowed" });
                return;
            }

            var stats = new WafStatistics();
            await WriteJsonResponse(context.Response, 200, stats);
        }

        public async Task HandleGetViolationsAsync(HttpListenerContext context)
        {
            if (context.Request.HttpMethod != "GET")
            {
                await WriteJsonResponse(context.Response, 405, new { error = "Method Not Allowed" });
                return;
            }

            var violations = new List<WafViolation>();
            await WriteJsonResponse(context.Response, 200, violations);
        }

        public async Task HandleGetBlockedIpsAsync(HttpListenerContext context)
        {
            if (context.Request.HttpMethod != "GET")
            {
                await WriteJsonResponse(context.Response, 405, new { error = "Method Not Allowed" });
                return;
            }

            var now = DateTime.UtcNow;
            var activeBlocks = _blockedIps.Values
                .Where(b => b.BlockedUntil > now)
                .ToDictionary(b => b.Ip, b => b.BlockCount);

            await WriteJsonResponse(context.Response, 200, activeBlocks);
        }

        public async Task HandleUnblockIpAsync(HttpListenerContext context, string ip)
        {
            if (context.Request.HttpMethod != "DELETE")
            {
                await WriteJsonResponse(context.Response, 405, new { error = "Method Not Allowed" });
                return;
            }

            if (_blockedIps.TryRemove(ip, out _))
            {
                SaveBlockedIps();
            }
            _logger.LogInformation($"[CPANEL-WAF] Unblocked IP: {ip}");

            await WriteJsonResponse(context.Response, 200, new { success = true });
        }

        public async Task HandleBlockIpAsync(HttpListenerContext context)
        {
            if (context.Request.HttpMethod != "POST")
            {
                await WriteJsonResponse(context.Response, 405, new { error = "Method Not Allowed" });
                return;
            }

            try
            {
                using var reader = new StreamReader(context.Request.InputStream);
                var body = await reader.ReadToEndAsync();
                var request = JsonSerializer.Deserialize<BlockIpRequest>(body, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

                if (string.IsNullOrEmpty(request?.Ip))
                {
                    await WriteJsonResponse(context.Response, 400, new { error = "IP is required" });
                    return;
                }

                var duration = request.DurationMinutes ?? 60;
                var blockedUntil = DateTime.UtcNow.AddMinutes(duration);

                var ipInfo = new BlockedIpInfo
                {
                    Ip = request.Ip,
                    BlockedAt = DateTime.UtcNow,
                    BlockedUntil = blockedUntil,
                    BlockCount = 1
                };

                _blockedIps[request.Ip] = ipInfo;
                SaveBlockedIps();

                _logger.LogInformation($"[CPANEL-WAF] Blocked IP: {request.Ip} for {duration} minutes");

                await WriteJsonResponse(context.Response, 200, new { success = true });
            }
            catch (Exception ex)
            {
                _logger.LogError($"[CPANEL-WAF] Block IP error: {ex.Message}");
                await WriteJsonResponse(context.Response, 500, new { error = "Internal server error" });
            }
        }

        public async Task HandleGetStatusAsync(HttpListenerContext context)
        {
            if (context.Request.HttpMethod != "GET")
            {
                await WriteJsonResponse(context.Response, 405, new { error = "Method Not Allowed" });
                return;
            }

            var status = new
            {
                enabled = _config.IsEnabled,
                mode = _config.IsEnabled ? "blocking" : "monitoring",
                rulesActive = _wafRules.Values.Count(r => r.IsEnabled),
                rulesTotal = _wafRules.Count,
                blockedIps = _blockedIps.Count,
                lastUpdated = DateTime.UtcNow
            };

            await WriteJsonResponse(context.Response, 200, status);
        }

        public async Task HandleGetRulesAsync(HttpListenerContext context)
        {
            if (context.Request.HttpMethod != "GET")
            {
                await WriteJsonResponse(context.Response, 405, new { error = "Method Not Allowed" });
                return;
            }

            var rules = _wafRules.Values.ToList();
            await WriteJsonResponse(context.Response, 200, rules);
        }

        public async Task HandleToggleRuleAsync(HttpListenerContext context, string ruleId)
        {
            if (context.Request.HttpMethod != "POST")
            {
                await WriteJsonResponse(context.Response, 405, new { error = "Method Not Allowed" });
                return;
            }

            if (!_wafRules.TryGetValue(ruleId, out var rule))
            {
                await WriteJsonResponse(context.Response, 404, new { error = "Rule not found" });
                return;
            }

            try
            {
                using var reader = new StreamReader(context.Request.InputStream);
                var body = await reader.ReadToEndAsync();
                var request = JsonSerializer.Deserialize<ToggleRuleRequest>(body, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

                if (request.IsEnabled.HasValue)
                {
                    rule.IsEnabled = request.IsEnabled.Value;
                }
                else
                {
                    rule.IsEnabled = !rule.IsEnabled;
                }

                _logger.LogInformation($"[CPANEL-WAF] Rule {ruleId} toggled to {rule.IsEnabled}");

                await WriteJsonResponse(context.Response, 200, new { success = true, ruleId, isEnabled = rule.IsEnabled });
            }
            catch (Exception ex)
            {
                _logger.LogError($"[CPANEL-WAF] Toggle rule error: {ex.Message}");
                await WriteJsonResponse(context.Response, 500, new { error = "Internal server error" });
            }
        }

        public async Task HandleUnblockIpPostAsync(HttpListenerContext context, string ip)
        {
            if (context.Request.HttpMethod != "POST")
            {
                await WriteJsonResponse(context.Response, 405, new { error = "Method Not Allowed" });
                return;
            }

            if (_blockedIps.TryRemove(ip, out _))
            {
                SaveBlockedIps();
            }
            _logger.LogInformation($"[CPANEL-WAF] Unblocked IP via POST: {ip}");

            await WriteJsonResponse(context.Response, 200, new { success = true });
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

    public class WafConfig
    {
        public bool IsEnabled { get; set; } = true;
        public bool BlockSqlInjection { get; set; } = true;
        public bool BlockXss { get; set; } = true;
        public bool BlockPathTraversal { get; set; } = true;
        public bool BlockInvalidJson { get; set; } = false;
        public int MaxRequestSize { get; set; } = 10485760;
        public int RateLimitPerMinute { get; set; } = 1000;
    }

    public class WafStatistics
    {
        public DateTime StartTime { get; set; } = DateTime.UtcNow;
        public long TotalRequests { get; set; } = 0;
        public long BlockedRequests { get; set; } = 0;
        public long ViolationsDetected { get; set; } = 0;
        public Dictionary<string, int> ViolationsByType { get; set; } = new();
        public Dictionary<string, int> TopBlockedIps { get; set; } = new();
    }

    public class WafViolation
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public DateTime Timestamp { get; set; } = DateTime.UtcNow;
        public string Ip { get; set; } = string.Empty;
        public string ViolationType { get; set; } = string.Empty;
        public string RequestPath { get; set; } = string.Empty;
        public string RequestBody { get; set; } = string.Empty;
        public bool Blocked { get; set; } = false;
    }

    public class BlockIpRequest
    {
        public string? Ip { get; set; }
        public int? DurationMinutes { get; set; }
    }

    public class UpdateWafConfigRequest
    {
        public bool? IsEnabled { get; set; }
        public bool? BlockSqlInjection { get; set; }
        public bool? BlockXss { get; set; }
        public bool? BlockPathTraversal { get; set; }
        public bool? BlockInvalidJson { get; set; }
        public int? MaxRequestSize { get; set; }
        public int? RateLimitPerMinute { get; set; }
    }

    public class BlockedIpInfo
    {
        public string Ip { get; set; } = string.Empty;
        public DateTime BlockedAt { get; set; }
        public DateTime BlockedUntil { get; set; }
        public string? Reason { get; set; }
        public int BlockCount { get; set; }
    }

    public class WafRule
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public bool IsEnabled { get; set; } = true;
        public string Severity { get; set; } = "Medium";
    }

    public class ToggleRuleRequest
    {
        public bool? IsEnabled { get; set; }
    }
}
