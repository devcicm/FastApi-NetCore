using FastApi_NetCore.Core.Interfaces;
using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace FastApi_NetCore.Core.Cpanel.Handlers
{
    public class StatusHandler
    {
        private readonly ILoggerService _logger;
        private readonly ConcurrentQueue<CpanelEvent> _eventQueue;
        private readonly ServerStatistics _stats;
        private static volatile bool _restartPending = false;
        private static DateTime? _restartScheduledTime = null;

        public StatusHandler(
            ILoggerService logger,
            ConcurrentQueue<CpanelEvent> eventQueue)
        {
            _logger = logger;
            _eventQueue = eventQueue;
            _stats = new ServerStatistics
            {
                StartTime = DateTime.UtcNow,
                TotalRequestsHandled = 0
            };
        }

        public async Task HandleAsync(HttpListenerContext context)
        {
            if (context.Request.HttpMethod != "GET")
            {
                await WriteJsonResponse(context.Response, 405, new { error = "Method Not Allowed" });
                return;
            }

            var response = new
            {
                status = "Healthy",
                version = "1.0.0",
                uptime = (DateTime.UtcNow - _stats.StartTime).TotalSeconds,
                totalRequests = _stats.TotalRequestsHandled,
                activeConnections = _stats.CurrentActiveConnections,
                timestamp = DateTime.UtcNow,
                waf = (object?)null,
                metrics = new
                {
                    requestsPerSecond = _stats.RequestsPerSecond,
                    averageResponseTime = _stats.AverageResponseTime.TotalMilliseconds,
                    cpuUsage = GetCpuUsage(),
                    memoryUsage = GetMemoryUsage()
                }
            };

            await WriteJsonResponse(context.Response, 200, response);
        }

        public async Task HandleGetRestartStatusAsync(HttpListenerContext context)
        {
            if (context.Request.HttpMethod != "GET")
            {
                await WriteJsonResponse(context.Response, 405, new { error = "Method Not Allowed" });
                return;
            }

            var response = new
            {
                isRestartPending = _restartPending,
                scheduledTime = _restartScheduledTime,
                message = _restartPending ? "Restart is scheduled" : "No restart pending"
            };

            await WriteJsonResponse(context.Response, 200, response);
        }

        public async Task HandleExecuteRestartAsync(HttpListenerContext context)
        {
            if (context.Request.HttpMethod != "POST")
            {
                await WriteJsonResponse(context.Response, 405, new { error = "Method Not Allowed" });
                return;
            }

            _restartPending = true;
            _restartScheduledTime = DateTime.UtcNow.AddSeconds(30);

            _logger.LogInformation("[CPANEL-STATUS] Restart requested - will execute in 30 seconds");

            await WriteJsonResponse(context.Response, 200, new
            {
                success = true,
                message = "Restart scheduled in 30 seconds",
                scheduledTime = _restartScheduledTime
            });
        }

        private static double GetCpuUsage()
        {
            try
            {
                return Process.GetCurrentProcess().TotalProcessorTime.TotalMilliseconds / 
                       Environment.ProcessorCount / 10;
            }
            catch
            {
                return 0;
            }
        }

        private static double GetMemoryUsage()
        {
            try
            {
                var process = Process.GetCurrentProcess();
                return (double)process.WorkingSet64 / Environment.WorkingSet * 100;
            }
            catch
            {
                return 0;
            }
        }

        public static async Task WriteJsonResponse(HttpListenerResponse response, int statusCode, object? data)
        {
            response.StatusCode = statusCode;
            response.ContentType = "application/json; charset=utf-8";
            response.Headers["Cache-Control"] = "no-cache";

            if (data != null)
            {
                var options = new JsonSerializerOptions
                {
                    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                    DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
                };
                var json = JsonSerializer.Serialize(data, options);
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

    public class CpanelEvent
    {
        public string EventId { get; set; } = Guid.NewGuid().ToString("N");
        public string EventType { get; set; } = string.Empty;
        public DateTime Timestamp { get; set; } = DateTime.UtcNow;
        public string? TenantId { get; set; }
        public string? ContractId { get; set; }
        public object? Payload { get; set; }
        public string Message { get; set; } = string.Empty;
    }
}
