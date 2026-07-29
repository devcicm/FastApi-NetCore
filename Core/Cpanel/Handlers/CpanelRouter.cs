using FastApi_NetCore.Core.Interfaces;
using System;
using System.IO;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using System.Collections.Concurrent;

namespace FastApi_NetCore.Core.Cpanel.Handlers
{
    public class CpanelRouter
    {
        private readonly ILoggerService _logger;
        private readonly AuthHandler _authHandler;
        private readonly StatusHandler _statusHandler;
        private readonly TenantHandler _tenantHandler;
        private readonly ContractHandler _contractHandler;
        private readonly WafHandler _wafHandler;
        private readonly SettingsHandler _settingsHandler;
        private readonly EventsHandler _eventsHandler;
        private readonly NotificationsConfigHandler _notificationsConfigHandler;
        private readonly TrafficHandler _trafficHandler;
        private readonly ConcurrentDictionary<string, SseClient> _sseClients;

        public CpanelRouter(
            ILoggerService logger,
            AuthHandler authHandler,
            StatusHandler statusHandler,
            TenantHandler tenantHandler,
            ContractHandler contractHandler,
            WafHandler wafHandler,
            SettingsHandler settingsHandler,
            EventsHandler eventsHandler,
            NotificationsConfigHandler notificationsConfigHandler,
            TrafficHandler trafficHandler)
        {
            _logger = logger;
            _authHandler = authHandler;
            _statusHandler = statusHandler;
            _tenantHandler = tenantHandler;
            _contractHandler = contractHandler;
            _wafHandler = wafHandler;
            _settingsHandler = settingsHandler;
            _eventsHandler = eventsHandler;
            _notificationsConfigHandler = notificationsConfigHandler;
            _trafficHandler = trafficHandler;
            _sseClients = new ConcurrentDictionary<string, SseClient>();
        }

        public async Task HandleRequestAsync(HttpListenerContext context)
        {
            var path = context.Request.Url?.AbsolutePath ?? "/";
            var method = context.Request.HttpMethod;

            if (path.StartsWith("/cpanel"))
            {
                path = path.Substring("/cpanel".Length);
                if (string.IsNullOrEmpty(path))
                    path = "/";
            }

            _logger.LogDebug($"[CPANEL-ROUTER] {method} {path}");

            try
            {
                if (path == "/api/auth/login" && method == "POST")
                {
                    await _authHandler.HandleLoginAsync(context);
                }
                else if (path == "/api/auth/refresh" && method == "POST")
                {
                    await _authHandler.HandleRefreshAsync(context);
                }
                else if (path == "/api/status" && method == "GET")
                {
                    await _statusHandler.HandleAsync(context);
                }
                else if (path == "/api/restart/status" && method == "GET")
                {
                    await _statusHandler.HandleGetRestartStatusAsync(context);
                }
                else if (path == "/api/restart/execute" && method == "POST")
                {
                    await _statusHandler.HandleExecuteRestartAsync(context);
                }
                else if (path == "/api/tenants" && method == "GET")
                {
                    await _tenantHandler.HandleListAsync(context);
                }
                else if (path == "/api/tenants" && method == "POST")
                {
                    await _tenantHandler.HandleCreateAsync(context);
                }
                else if (path.StartsWith("/api/tenants/") && method == "GET")
                {
                    var id = path.Substring("/api/tenants/".Length);
                    await _tenantHandler.HandleGetAsync(context, id);
                }
                else if (path.StartsWith("/api/tenants/") && method == "PUT")
                {
                    var id = path.Substring("/api/tenants/".Length);
                    await _tenantHandler.HandleUpdateAsync(context, id);
                }
                else if (path.StartsWith("/api/tenants/") && method == "DELETE")
                {
                    var id = path.Substring("/api/tenants/".Length);
                    await _tenantHandler.HandleDeleteAsync(context, id);
                }
                else if (path.StartsWith("/api/tenants/") && path.EndsWith("/suspend") && method == "POST")
                {
                    var id = path.Substring("/api/tenants/".Length).Replace("/suspend", "");
                    await _tenantHandler.HandleSuspendAsync(context, id);
                }
                else if (path.StartsWith("/api/tenants/") && path.EndsWith("/activate") && method == "POST")
                {
                    var id = path.Substring("/api/tenants/".Length).Replace("/activate", "");
                    await _tenantHandler.HandleActivateAsync(context, id);
                }
                else if (path == "/api/contracts" && method == "GET")
                {
                    await _contractHandler.HandleListAsync(context);
                }
                else if (path == "/api/contracts" && method == "POST")
                {
                    await _contractHandler.HandleCreateAsync(context);
                }
                else if (path.StartsWith("/api/contracts/") && method == "GET")
                {
                    var id = path.Substring("/api/contracts/".Length);
                    await _contractHandler.HandleGetAsync(context, id);
                }
                else if (path.StartsWith("/api/contracts/") && method == "PUT")
                {
                    var id = path.Substring("/api/contracts/".Length);
                    await _contractHandler.HandleUpdateAsync(context, id);
                }
                else if (path.StartsWith("/api/contracts/") && path.EndsWith("/terminate") && method == "POST")
                {
                    var id = path.Substring("/api/contracts/".Length).Replace("/terminate", "");
                    await _contractHandler.HandleTerminateAsync(context, id);
                }
                else if (path == "/api/waf/config" && method == "GET")
                {
                    await _wafHandler.HandleGetConfigAsync(context);
                }
                else if (path == "/api/waf/config" && method == "PUT")
                {
                    await _wafHandler.HandleUpdateConfigAsync(context);
                }
                else if (path == "/api/waf/stats" && method == "GET")
                {
                    await _wafHandler.HandleGetStatsAsync(context);
                }
                else if (path == "/api/waf/violations" && method == "GET")
                {
                    await _wafHandler.HandleGetViolationsAsync(context);
                }
                else if (path == "/api/waf/blocked-ips" && method == "GET")
                {
                    await _wafHandler.HandleGetBlockedIpsAsync(context);
                }
                else if (path.StartsWith("/api/waf/blocked-ips/") && method == "DELETE")
                {
                    var ip = path.Substring("/api/waf/blocked-ips/".Length);
                    await _wafHandler.HandleUnblockIpAsync(context, ip);
                }
                else if (path == "/api/waf/block" && method == "POST")
                {
                    await _wafHandler.HandleBlockIpAsync(context);
                }
                else if (path == "/api/waf/status" && method == "GET")
                {
                    await _wafHandler.HandleGetStatusAsync(context);
                }
                else if (path == "/api/waf/rules" && method == "GET")
                {
                    await _wafHandler.HandleGetRulesAsync(context);
                }
                else if (path.StartsWith("/api/waf/rules/") && path.EndsWith("/toggle") && method == "POST")
                {
                    var ruleId = path.Substring("/api/waf/rules/".Length).Replace("/toggle", "");
                    await _wafHandler.HandleToggleRuleAsync(context, ruleId);
                }
                else if (path.StartsWith("/api/waf/ip/") && path.EndsWith("/unblock") && method == "POST")
                {
                    var ip = path.Substring("/api/waf/ip/".Length).Replace("/unblock", "");
                    await _wafHandler.HandleUnblockIpPostAsync(context, ip);
                }
                else if (path == "/api/settings" && method == "GET")
                {
                    await _settingsHandler.HandleGetAllAsync(context);
                }
                else if (path == "/api/settings/features" && method == "GET")
                {
                    await _settingsHandler.HandleGetFeaturesAsync(context);
                }
                else if (path == "/api/settings/history" && method == "GET")
                {
                    await _settingsHandler.HandleGetHistoryAsync(context);
                }
                else if (path.StartsWith("/api/settings/") && path.EndsWith("/history"))
                {
                    var section = path.Substring("/api/settings/".Length).Replace("/history", "");
                    context.Request.QueryString["section"] = section;
                    await _settingsHandler.HandleGetHistoryAsync(context);
                }
                else if (path.StartsWith("/api/settings/history/") && method == "GET")
                {
                    var changeId = path.Substring("/api/settings/history/".Length);
                    await _settingsHandler.HandleGetChangeAsync(context, changeId);
                }
                else if (path.StartsWith("/api/settings/history/") && path.EndsWith("/rollback") && method == "POST")
                {
                    var changeId = path.Substring("/api/settings/history/".Length).Replace("/rollback", "");
                    await _settingsHandler.HandleRollbackAsync(context, changeId);
                }
                else if (path.StartsWith("/api/settings/") && method == "GET")
                {
                    var section = path.Substring("/api/settings/".Length);
                    await _settingsHandler.HandleGetSectionAsync(context, section);
                }
                else if (path.StartsWith("/api/settings/") && method == "PUT")
                {
                    var section = path.Substring("/api/settings/".Length);
                    await _settingsHandler.HandleUpdateSectionAsync(context, section);
                }
                else if (path.StartsWith("/api/settings/") && path.EndsWith("/reset") && method == "POST")
                {
                    var section = path.Substring("/api/settings/".Length).Replace("/reset", "");
                    await _settingsHandler.HandleResetSectionAsync(context, section);
                }
                else if (path == "/api/features" && method == "GET")
                {
                    await _settingsHandler.HandleGetFeaturesAsync(context);
                }
                else if (path.StartsWith("/api/features/") && path.EndsWith("/toggle") && method == "PUT")
                {
                    var featureId = path.Substring("/api/features/".Length).Replace("/toggle", "");
                    await _settingsHandler.HandleToggleFeatureAsync(context, featureId);
                }
                else if (path.StartsWith("/api/contracts/") && path.EndsWith("/cancel") && method == "POST")
                {
                    var id = path.Substring("/api/contracts/".Length).Replace("/cancel", "");
                    await _contractHandler.HandleCancelAsync(context, id);
                }
                else if (path == "/api/events" && method == "GET")
                {
                    await _eventsHandler.HandleListAsync(context);
                }
                else if (path == "/api/events/stats" && method == "GET")
                {
                    await _eventsHandler.HandleStatsAsync(context);
                }
                else if (path == "/api/events/stream" && method == "GET")
                {
                    await _eventsHandler.HandleSseStreamAsync(context);
                }
                else if (path.StartsWith("/api/events/") && method == "GET")
                {
                    var id = path.Substring("/api/events/".Length);
                    await _eventsHandler.HandleGetAsync(context, id);
                }
                else if (path == "/api/notifications/config" && method == "GET")
                {
                    await _notificationsConfigHandler.HandleGetConfigAsync(context);
                }
                else if (path == "/api/notifications/config" && method == "PUT")
                {
                    await _notificationsConfigHandler.HandleUpdateConfigAsync(context);
                }
                else if (path == "/api/health" && method == "GET")
                {
                    await _trafficHandler.HandleHealthAsync(context);
                }
                else if (path == "/api/traffic/config" && method == "GET")
                {
                    await _trafficHandler.HandleGetTrafficConfigAsync(context);
                }
                else if (path == "/api/traffic/config" && method == "PUT")
                {
                    await _trafficHandler.HandleUpdateTrafficConfigAsync(context);
                }
                else if (path == "/api/metrics/realtime" && method == "GET")
                {
                    await _trafficHandler.HandleMetricsRealtimeAsync(context);
                }
                else if (path.StartsWith("/api/ingest/") && method == "POST")
                {
                    var tenantId = path.Substring("/api/ingest/".Length);
                    await _trafficHandler.HandleIngestAsync(context, tenantId);
                }
                else
                {
                    await ServeStaticFileAsync(context, path);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError($"[CPANEL-ROUTER] Error handling {path}: {ex.Message}");
                await WriteJsonResponse(context.Response, 500, new { error = "Internal server error" });
            }
        }

        private async Task ServeStaticFileAsync(HttpListenerContext context, string path)
        {
            if (path == "/") path = "/index.html";

            var basePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Core", "Cpanel", "Static");
            var filePath = Path.Combine(basePath, path.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));

            if (!File.Exists(filePath))
            {
                context.Response.StatusCode = 404;
                context.Response.ContentType = "text/plain";
                await context.Response.OutputStream.WriteAsync(Encoding.UTF8.GetBytes("Not Found"));
                return;
            }

            var ext = Path.GetExtension(filePath).ToLower();
            var contentType = ext switch
            {
                ".html" => "text/html; charset=utf-8",
                ".css" => "text/css; charset=utf-8",
                ".js" => "application/javascript; charset=utf-8",
                ".json" => "application/json; charset=utf-8",
                ".png" => "image/png",
                ".jpg" or ".jpeg" => "image/jpeg",
                ".svg" => "image/svg+xml",
                ".ico" => "image/x-icon",
                _ => "application/octet-stream"
            };

            context.Response.ContentType = contentType;
            context.Response.Headers["Cache-Control"] = "public, max-age=3600";

            var bytes = await File.ReadAllBytesAsync(filePath);
            context.Response.ContentLength64 = bytes.Length;
            await context.Response.OutputStream.WriteAsync(bytes);
        }

        private static async Task WriteJsonResponse(HttpListenerResponse response, int statusCode, object? data)
        {
            response.StatusCode = statusCode;
            response.ContentType = "application/json; charset=utf-8";

            if (data != null)
            {
                var json = System.Text.Json.JsonSerializer.Serialize(data, new System.Text.Json.JsonSerializerOptions
                {
                    PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase,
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
        }
    }
}
