using FastApi_NetCore.Core.Cpanel.Configuration;
using FastApi_NetCore.Core.Interfaces;
using FastApi_NetCore.Core.Interfaces.Observability;
using FastApi_NetCore.Features.Logging;
using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace FastApi_NetCore.Core.Cpanel
{
    public class CpanelServerProvider : IDisposable
    {
        private readonly ILoggerService _logger;
        private readonly ITracer _tracer;
        private readonly IMetricsCollector _metrics;
        private readonly CpanelConfig _config;
        private readonly ConcurrentDictionary<string, Func<HttpListenerContext, Task>> _routes;
        private readonly ConcurrentDictionary<string, Func<HttpListenerContext, Task>> _middleware;
        private HttpListener? _listener;
        private CancellationTokenSource? _cts;
        private Task? _acceptLoopTask;
        private bool _isRunning;
        private bool _disposed;

        public string Name => "CPanel HTTP Server Provider";
        public Version Version => new(1, 0, 0);
        public HttpServerType ServerType => HttpServerType.Iocp;
        public bool IsRunning => _listener?.IsListening ?? false;
        public int Port => _config.Port;
        public string[] ListeningUrls => _listener?.Prefixes?.Count > 0
            ? _listener!.Prefixes.Cast<string>().ToArray()
            : Array.Empty<string>();

        public event Func<HttpListenerContext, Task>? OnHttpRequest;
        public event Action<string[]>? OnServerStarted;
        public event Action<string>? OnServerStopped;
        public event Action<string, string, Exception?>? OnServerError;

        private Func<HttpListenerContext, Task>? _fallbackHandler;

        public CpanelServerProvider(CpanelConfig config, ILoggerService logger)
        {
            _config = config;
            _logger = logger;
            _tracer = null!;
            _metrics = null!;
            _routes = new ConcurrentDictionary<string, Func<HttpListenerContext, Task>>();
            _middleware = new ConcurrentDictionary<string, Func<HttpListenerContext, Task>>();
        }

        public CpanelServerProvider(CpanelConfig config, ILoggerService logger, IMetricsCollector metrics, Func<HttpListenerContext, Task> fallbackHandler)
            : this(config, logger)
        {
            _metrics = metrics;
            _fallbackHandler = fallbackHandler;
        }

        public CpanelServerProvider(CpanelConfig config, ILoggerService logger, IMetricsCollector metrics, Func<HttpListenerContext, Task> fallbackHandler, ITracer tracer)
            : this(config, logger, metrics, fallbackHandler)
        {
            _tracer = tracer;
        }

        public void RegisterRoute(string method, string path, Func<HttpListenerContext, Task> handler)
        {
            var key = $"{method}:{path}";
            _routes[key] = handler;
            _logger.LogInformation($"[CPANEL-SERVER] Route registered: {method} {path}");
        }

        public void RegisterMiddleware(string path, Func<HttpListenerContext, Task> middleware)
        {
            _middleware[path] = middleware;
            _logger.LogInformation($"[CPANEL-SERVER] Middleware registered for: {path}");
        }

        public async Task StartAsync()
        {
            if (IsRunning || _disposed)
            {
                _logger.LogWarning("[CPANEL-SERVER] Server already running or disposed");
                return;
            }

            try
            {
                _listener = new HttpListener();
                _listener.Prefixes.Add($"http://127.0.0.1:{_config.Port}/");

                _listener.Start();
                _cts = new CancellationTokenSource();

                _logger.LogInformation($"[CPANEL-SERVER] Starting on port {_config.Port}");
                OnServerStarted?.Invoke(ListeningUrls);

                _acceptLoopTask = Task.Run(() => AcceptLoopAsync(_cts.Token));
                _isRunning = true;

                _logger.LogInformation($"[CPANEL-SERVER] Server started successfully");
            }
            catch (Exception ex)
            {
                _logger.LogError($"[CPANEL-SERVER] Failed to start: {ex.Message}");
                OnServerError?.Invoke("Start", ex.Message, ex);
                throw;
            }
        }

        public async Task StopAsync(TimeSpan? timeout = null)
        {
            if (!IsRunning || _disposed)
            {
                _logger.LogWarning("[CPANEL-SERVER] Server not running or already disposed");
                return;
            }

            try
            {
                _logger.LogInformation("[CPANEL-SERVER] Stopping...");
                _cts?.Cancel();

                if (_acceptLoopTask != null)
                {
                    try
                    {
                        await _acceptLoopTask.WaitAsync(timeout ?? TimeSpan.FromSeconds(5));
                    }
                    catch (TimeoutException)
                    {
                        _logger.LogWarning("[CPANEL-SERVER] Accept loop did not stop within timeout");
                    }
                }

                _listener?.Stop();
                _listener?.Close();
                _listener = null;
                _isRunning = false;

                OnServerStopped?.Invoke("Normal shutdown");
                _logger.LogInformation("[CPANEL-SERVER] Server stopped");
            }
            catch (Exception ex)
            {
                _logger.LogError($"[CPANEL-SERVER] Error stopping: {ex.Message}");
                OnServerError?.Invoke("Stop", ex.Message, ex);
            }
        }

        private async Task AcceptLoopAsync(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested && _listener?.IsListening == true)
            {
                try
                {
                    var context = await _listener.GetContextAsync();
                    _metrics?.IncrementCounter("cpanel.requests.accepted", 1);

                    _ = Task.Run(async () =>
                    {
                        try
                        {
                            await HandleRequestAsync(context);
                        }
                        catch (Exception ex)
                        {
                            _logger.LogError($"[CPANEL-SERVER] Request handling error: {ex.Message}");
                        }
                    }, ct);
                }
                catch (HttpListenerException ex) when (ex.ErrorCode == 995)
                {
                    break;
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _metrics?.IncrementCounter("cpanel.requests.accept_errors", 1);
                    StructuredLogger.LogSystemHealth(_logger, "CPANEL-SERVER", "ERROR",
                        new Dictionary<string, object> { ["error"] = ex.Message, ["component"] = "AcceptLoop" });
                    _logger.LogError($"[CPANEL-SERVER] Accept error: {ex.Message}");
                    OnServerError?.Invoke("AcceptLoop", ex.Message, ex);
                }
            }
        }

        private async Task HandleRequestAsync(HttpListenerContext context)
        {
            var stopwatch = Stopwatch.StartNew();
            var clientIp = context.Request.RemoteEndPoint?.Address.ToString() ?? "unknown";

            try
            {
                var method = context.Request.HttpMethod;
                var path = context.Request.Url?.AbsolutePath ?? "/";

                _logger.LogDebug($"[CPANEL-SERVER] {method} {path}");

                int statusCode = 200;
                try
                {
                    var routeKey = $"{method}:{path}";
                    if (_routes.TryGetValue(routeKey, out var handler))
                    {
                        await handler(context);
                    }
                    else if (_fallbackHandler != null)
                    {
                        await _fallbackHandler(context);
                    }
                    else if (path.StartsWith("/cpanel/api/"))
                    {
                        await HandleApiRequestAsync(context, method, path);
                    }
                    else if (path.StartsWith("/cpanel/"))
                    {
                        await HandleStaticRequestAsync(context, path);
                    }
                    else
                    {
                        statusCode = 404;
                        await WriteJsonResponse(context.Response, 404, new { error = "Not Found" });
                    }
                }
                catch (Exception ex)
                {
                    statusCode = 500;
                    _logger.LogError($"[CPANEL-SERVER] Request handling error: {ex.Message}");
                    OnServerError?.Invoke("RequestHandler", ex.Message, ex);
                    await WriteJsonResponse(context.Response, 500, new { error = "Internal Server Error" });
                }

                stopwatch.Stop();
                StructuredLogger.LogHttpRequest(_logger, method, path, clientIp, statusCode, stopwatch.ElapsedMilliseconds);
                _metrics.RecordHistogram("cpanel.request.duration", stopwatch.ElapsedMilliseconds,
                    new KeyValuePair<string, object?>("method", method),
                    new KeyValuePair<string, object?>("path", path),
                    new KeyValuePair<string, object?>("status", statusCode));

                OnHttpRequest?.Invoke(context);
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                _metrics.IncrementCounter("cpanel.requests.errors", 1);
                _logger.LogError($"[CPANEL-SERVER] Request handling error: {ex.Message}");
                OnServerError?.Invoke("RequestHandler", ex.Message, ex);

                try
                {
                    await WriteJsonResponse(context.Response, 500, new { error = "Internal Server Error" });
                }
                catch { }
            }
        }

        private async Task HandleApiRequestAsync(HttpListenerContext context, string method, string path)
        {
            var routePath = path.Substring("/cpanel/api/".Length);
            var routeKey = $"{method}:/{routePath}";
            
            if (_routes.TryGetValue(routeKey, out var handler))
            {
                await handler(context);
            }
            else
            {
                await WriteJsonResponse(context.Response, 404, new { error = "API endpoint not found", path = routePath });
            }
        }

        private async Task HandleStaticRequestAsync(HttpListenerContext context, string path)
        {
            var filePath = path.Substring("/cpanel/".Length);
            
            if (string.IsNullOrEmpty(filePath) || filePath == "/")
            {
                filePath = "index.html";
            }

            filePath = filePath.TrimStart('/');

            var dataPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, _config.DataStorePath, "..", "Static", filePath);
            dataPath = Path.GetFullPath(dataPath);

            if (!dataPath.StartsWith(Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, _config.DataStorePath, "..", "Static"))))
            {
                await WriteJsonResponse(context.Response, 403, new { error = "Forbidden" });
                return;
            }

            if (File.Exists(dataPath))
            {
                var contentType = GetContentType(filePath);
                context.Response.ContentType = contentType;
                
                var content = await File.ReadAllBytesAsync(dataPath);
                context.Response.ContentLength64 = content.Length;
                
                await context.Response.OutputStream.WriteAsync(content);
                context.Response.StatusCode = 200;
            }
            else
            {
                await WriteJsonResponse(context.Response, 404, new { error = "Static file not found", path = filePath });
            }
        }

        private static string GetContentType(string path)
        {
            var ext = Path.GetExtension(path).ToLowerInvariant();
            return ext switch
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
        }

        public static async Task WriteJsonResponse(HttpListenerResponse response, int statusCode, object? data)
        {
            response.StatusCode = statusCode;
            response.ContentType = "application/json; charset=utf-8";
            response.Headers["Cache-Control"] = "no-cache";

            if (data != null)
            {
                var options = new global::System.Text.Json.JsonSerializerOptions
                {
                    PropertyNamingPolicy = global::System.Text.Json.JsonNamingPolicy.CamelCase,
                    DefaultIgnoreCondition = global::System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
                };
                var json = global::System.Text.Json.JsonSerializer.Serialize(data, options);
                var bytes = Encoding.UTF8.GetBytes(json);
                response.ContentLength64 = bytes.Length;
                await response.OutputStream.WriteAsync(bytes);
            }
            else
            {
                response.ContentLength64 = 0;
            }
        }

        public void Dispose()
        {
            DisposeAsync().GetAwaiter().GetResult();
        }

        public async Task DisposeAsync()
        {
            if (_disposed) return;
            _disposed = true;

            await StopAsync(TimeSpan.FromSeconds(5));
            _cts?.Dispose();

            GC.SuppressFinalize(this);
        }
    }
}
