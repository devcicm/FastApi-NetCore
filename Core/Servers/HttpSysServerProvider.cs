#if WINDOWS
using FastApi_NetCore.Core.Configuration;
using FastApi_NetCore.Core.Interfaces;
using Microsoft.AspNetCore.Server.HttpSys;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace FastApi_NetCore.Core.Servers
{
    /// <summary>
    /// Servidor HTTP usando HTTP.SYS kernel-mode driver (solo Windows)
    /// Máximo rendimiento en Windows usando el driver del kernel
    /// </summary>
    public class HttpSysServerProvider : BaseHttpServerProvider
    {
        private RequestQueue? _requestQueue;
        private CancellationTokenSource? _listenerCts;
        private Task? _listenerTask;
        private bool _isNativeWindows;

        public override string Name => "HTTP.SYS Server Provider";
        public override Version Version => new(1, 0, 0);
        public override HttpServerType ServerType => HttpServerType.HttpSys;

        public override ServerCapabilities Capabilities { get; } = new()
        {
            SupportsHttp2 = true,
            SupportsHttp3 = false,
            SupportsWebSockets = true,
            SupportsSSL = true,
            SupportsCompression = true,
            MaxConcurrentConnections = 100000,
            RequiresExternalCertificate = true,
            SupportedProtocols = new[] { "HTTP/1.0", "HTTP/1.1", "HTTP/2" }
        };

        public override bool IsRunning => _requestQueue != null && _listenerTask != null;
        public override string[] ListeningUrls { get; private set; } = Array.Empty<string>();

        public HttpSysServerProvider(ILoggerService logger) : base(logger)
        {
            _isNativeWindows = RuntimeInformation.IsOSPlatform(OSPlatform.Windows);
            if (!_isNativeWindows)
            {
                Logger.LogWarning("[HTTP-SYS] HTTP.SYS solo está disponible en Windows. Se usará fallback IOCP.");
            }
        }

        public override async Task StartAsync(ServerConfig config)
        {
            if (!_isNativeWindows)
            {
                Logger.LogError("[HTTP-SYS] No disponible en esta plataforma");
                RaiseServerError("Platform", "HTTP.SYS solo disponible en Windows", new PlatformNotSupportedException(), true);
                return;
            }

            if (IsRunning)
            {
                Logger.LogWarning("[HTTP-SYS] El servidor ya está corriendo");
                return;
            }

            try
            {
                Logger.LogInformation("[HTTP-SYS] Iniciando HTTP.SYS server...");

                var validation = ValidateConfiguration(config);
                if (!validation.IsValid)
                {
                    var errorMsg = $"Configuración inválida: {string.Join(", ", validation.Errors)}";
                    Logger.LogError($"[HTTP-SYS] {errorMsg}");
                    RaiseServerError("Configuration", errorMsg, new InvalidOperationException(errorMsg), true);
                    return;
                }

                var uri = new Uri(config.HttpPrefix.TrimEnd('/'));
                var port = uri.Port > 0 ? uri.Port : 80;
                var hostname = uri.Host == "+" || uri.Host == "*" ? "+" : uri.Host;

                _requestQueue = new RequestQueue();

                var urlPrefix = $"http://{hostname}:{port}/";
                ListeningUrls = new[] { urlPrefix };

                Statistics.StartTime = DateTime.UtcNow;
                Statistics.TotalRequestsHandled = 0;
                Statistics.ErrorCount = 0;

                CancellationTokenSource = new CancellationTokenSource();
                _listenerCts = CancellationTokenSource.CreateLinkedTokenSource(CancellationTokenSource.Token);
                _listenerTask = Task.Run(() => ListenAsync(urlPrefix, _listenerCts.Token));

                Logger.LogInformation($"[HTTP-SYS] Servidor iniciado en {urlPrefix}");
                RaiseServerStarted(ListeningUrls);
            }
            catch (Exception ex)
            {
                Logger.LogError($"[HTTP-SYS] Error iniciando servidor: {ex.Message}");
                RaiseServerError("Startup", ex.Message, ex, true);
                throw;
            }
        }

        private async Task ListenAsync(string urlPrefix, CancellationToken cancellationToken)
        {
            Logger.LogInformation("[HTTP-SYS] Iniciando listener loop");

            try
            {
                while (!cancellationToken.IsCancellationRequested && _requestQueue != null)
                {
                    try
                    {
                        var context = await _requestQueue.WaitForRequestAsync(cancellationToken);

                        if (context != null)
                        {
                            _ = Task.Run(async () =>
                            {
                                try
                                {
                                    await ProcessRequestAsync(context);
                                }
                                catch (Exception ex)
                                {
                                    Logger.LogError($"[HTTP-SYS] Error procesando request: {ex.Message}");
                                    Statistics.ErrorCount++;
                                    RaiseServerError("RequestProcessing", ex.Message, ex, false);
                                }
                            }, cancellationToken);
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }
                    catch (Exception ex)
                    {
                        Logger.LogError($"[HTTP-SYS] Error en listener loop: {ex.Message}");
                        RaiseServerError("ListenerLoop", ex.Message, ex, false);
                    }
                }
            }
            catch (OperationCanceledException)
            {
            }

            Logger.LogInformation("[HTTP-SYS] Listener loop terminado");
        }

        private async Task ProcessRequestAsync(RequestContext context)
        {
            var startTime = DateTime.UtcNow;

            try
            {
                Interlocked.Increment(ref Statistics.TotalRequestsHandled);
                Interlocked.Add(ref Statistics.TotalBytesReceived, context.Request.ContentLength);

                RaiseHttpRequest(CreateHttpListenerContext(context));

                await context.Response.SendHeadersAsync();

                Statistics.CurrentActiveConnections = GetCurrentConnections();
            }
            catch (Exception ex)
            {
                Logger.LogError($"[HTTP-SYS] Error enviando respuesta: {ex.Message}");
                Interlocked.Increment(ref Statistics.ErrorCount);
            }
        }

        private HttpListenerContext CreateHttpListenerContext(RequestContext requestContext)
        {
            var request = new HttpListenerRequest
            {
                HttpMethod = requestContext.Request.Method,
                Url = requestContext.Request.Path,
                Headers = new WebHeaderCollection(),
                ContentLength64 = requestContext.Request.ContentLength,
                ContentType = requestContext.Request.ContentType
            };

            foreach (var header in requestContext.Request.Headers)
            {
                request.Headers[header.Key] = header.Value;
            }

            var response = new HttpListenerResponse
            {
                StatusCode = 200,
                ContentType = "text/html"
            };

            return new HttpListenerContext(request, response);
        }

        public override async Task StopAsync(TimeSpan? timeout = null)
        {
            if (!IsRunning)
            {
                Logger.LogWarning("[HTTP-SYS] El servidor no está corriendo");
                return;
            }

            try
            {
                Logger.LogInformation("[HTTP-SYS] Deteniendo servidor...");
                _listenerCts?.Cancel();

                var timeoutToUse = timeout ?? TimeSpan.FromSeconds(30);
                if (_listenerTask != null)
                {
                    try
                    {
                        await _listenerTask.WaitAsync(timeoutToUse);
                    }
                    catch (TimeoutException)
                    {
                        Logger.LogWarning("[HTTP-SYS] Timeout esperando el cierre del listener");
                    }
                }

                _requestQueue?.Shutdown(TimeSpan.FromSeconds(5));
                _requestQueue?.Dispose();

                Logger.LogInformation("[HTTP-SYS] Servidor detenido");
                RaiseServerStopped("Graceful shutdown");
            }
            catch (Exception ex)
            {
                Logger.LogError($"[HTTP-SYS] Error deteniendo servidor: {ex.Message}");
                RaiseServerError("Shutdown", ex.Message, ex, false);
            }
        }

        public override async Task RestartAsync(ServerConfig config)
        {
            Logger.LogInformation("[HTTP-SYS] Reiniciando servidor...");
            await StopAsync();
            await StartAsync(config);
        }

        public override ValidationResult ValidateConfiguration(ServerConfig config)
        {
            var errors = new List<string>();
            var warnings = new List<string>();
            var recommendations = new List<string>();

            if (!_isNativeWindows)
            {
                errors.Add("HTTP.SYS solo está disponible en Windows");
                return new ValidationResult { IsValid = false, Errors = errors.ToArray() };
            }

            if (string.IsNullOrWhiteSpace(config.HttpPrefix))
            {
                errors.Add("HttpPrefix no puede estar vacío");
            }

            if (config.MaxConcurrentConnections > Capabilities.MaxConcurrentConnections)
            {
                warnings.Add($"MaxConcurrentConnections excede la capacidad ({Capabilities.MaxConcurrentConnections})");
            }

            return new ValidationResult
            {
                IsValid = errors.Count == 0,
                Errors = errors.ToArray(),
                Warnings = warnings.ToArray(),
                Recommendations = recommendations.ToArray()
            };
        }

        protected override long GetCurrentConnections()
        {
            return Statistics.CurrentActiveConnections;
        }

        public override void Dispose()
        {
            if (IsDisposed) return;

            try
            {
                StopAsync().Wait(TimeSpan.FromSeconds(10));
                _requestQueue?.Dispose();
                Logger.LogInformation("[HTTP-SYS] HTTP.SYS provider disposed");
            }
            catch (Exception ex)
            {
                Logger.LogError($"[HTTP-SYS] Error during disposal: {ex.Message}");
            }

            base.Dispose();
        }
    }

    internal class HttpSysHttpRequest
    {
        public string HttpMethod { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
        public WebHeaderCollection Headers { get; set; } = new();
        public long ContentLength64 { get; set; }
        public string ContentType { get; set; } = string.Empty;
    }

    internal class HttpSysHttpResponse
    {
        public int StatusCode { get; set; } = 200;
        public string ContentType { get; set; } = "text/html";
        public long ContentLength64 { get; set; }
        public bool KeepAlive { get; set; } = true;
    }

    internal class HttpSysHttpContext
    {
        public HttpSysHttpRequest Request { get; }
        public HttpSysHttpResponse Response { get; }

        public HttpSysHttpContext(HttpSysHttpRequest request, HttpSysHttpResponse response)
        {
            Request = request;
            Response = response;
        }
    }
}
#else
using FastApi_NetCore.Core.Configuration;
using FastApi_NetCore.Core.Interfaces;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace FastApi_NetCore.Core.Servers
{
    /// <summary>
    /// Fallback cuando no es Windows - redirige a IocpServerProvider
    /// </summary>
    public class HttpSysServerProvider : IocpServerProvider
    {
        public HttpSysServerProvider(ILoggerService logger) : base(logger)
        {
        }
    }
}
#endif
