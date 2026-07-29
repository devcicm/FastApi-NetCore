using FastApi_NetCore.Core.Configuration;
using FastApi_NetCore.Core.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;

namespace FastApi_NetCore.Core.Servers
{
    /// <summary>
    /// Implementación del servidor HTTP usando HttpListener (portable, fallback por defecto)
    /// Hereda de BaseHttpServerProvider para lógica común de estadísticas y eventos
    /// </summary>
    public class HttpListenerServerProvider : BaseHttpServerProvider
    {
        private readonly HttpListener _httpListener;
        private Task? _acceptLoopTask;

        public override string Name => "HttpListener Server Provider";
        public override Version Version => new(1, 0, 0);
        public override HttpServerType ServerType => HttpServerType.HttpListener;

        public override ServerCapabilities Capabilities { get; } = new()
        {
            SupportsHttp2 = false,
            SupportsHttp3 = false,
            SupportsWebSockets = true,
            SupportsSSL = true,
            SupportsCompression = false,
            MaxConcurrentConnections = 1000,
            RequiresExternalCertificate = true,
            SupportedProtocols = new[] { "HTTP/1.0", "HTTP/1.1" }
        };

        public override bool IsRunning => _httpListener?.IsListening ?? false;
        public override string[] ListeningUrls { get; protected set; } = Array.Empty<string>();

        public HttpListenerServerProvider(ILoggerService logger) : base(logger)
        {
            _httpListener = new HttpListener();
        }

        public override async Task StartAsync(ServerConfig config)
        {
            if (IsRunning)
            {
                Logger.LogWarning("[HTTP-LISTENER] El servidor ya está corriendo");
                return;
            }

            try
            {
                Logger.LogInformation("[HTTP-LISTENER] Iniciando HttpListener server...");

                var validation = ValidateConfiguration(config);
                if (!validation.IsValid)
                {
                    var errorMsg = $"Configuración inválida: {string.Join(", ", validation.Errors)}";
                    Logger.LogError($"[HTTP-LISTENER] {errorMsg}");
                    RaiseServerError("Configuration", errorMsg, new InvalidOperationException(errorMsg), true);
                    return;
                }

                _httpListener.Prefixes.Clear();
                _httpListener.Prefixes.Add(config.HttpPrefix);
                _httpListener.IgnoreWriteExceptions = true;

                if (Environment.OSVersion.Platform == PlatformID.Win32NT)
                {
                    try
                    {
                        var connectionLimitProperty = typeof(HttpListener).GetProperty("DefaultConnectionLimit");
                        connectionLimitProperty?.SetValue(_httpListener, Math.Min(config.MaxConcurrentConnections, Capabilities.MaxConcurrentConnections));
                    }
                    catch (Exception ex)
                    {
                        Logger.LogWarning($"[HTTP-LISTENER] No se pudo configurar límite de conexiones: {ex.Message}");
                    }
                }

                _statistics.StartTime = DateTime.UtcNow;
                _statistics.TotalRequestsHandled = 0;
                _statistics.ErrorCount = 0;

                _httpListener.Start();
                CancellationTokenSource = new CancellationTokenSource();
                _acceptLoopTask = Task.Run(() => AcceptConnectionsAsync(CancellationTokenSource.Token));

                Logger.LogInformation($"[HTTP-LISTENER] Servidor iniciado en {config.HttpPrefix}");
                RaiseServerStarted(ListeningUrls);
            }
            catch (Exception ex)
            {
                Logger.LogError($"[HTTP-LISTENER] Error iniciando servidor: {ex.Message}");
                RaiseServerError("Startup", ex.Message, ex, true);
                throw;
            }
        }

        public override async Task StopAsync(TimeSpan? timeout = null)
        {
            if (!IsRunning)
            {
                Logger.LogWarning("[HTTP-LISTENER] El servidor no está corriendo");
                return;
            }

            try
            {
                Logger.LogInformation("[HTTP-LISTENER] Deteniendo servidor...");
                CancellationTokenSource?.Cancel();
                _httpListener.Stop();

                var timeoutToUse = timeout ?? TimeSpan.FromSeconds(30);
                if (_acceptLoopTask != null)
                {
                    try
                    {
                        await _acceptLoopTask.WaitAsync(timeoutToUse);
                    }
                    catch (TimeoutException)
                    {
                        Logger.LogWarning("[HTTP-LISTENER] Timeout esperando el cierre del accept loop");
                    }
                }

                Logger.LogInformation("[HTTP-LISTENER] Servidor detenido");
                RaiseServerStopped("Graceful shutdown");
            }
            catch (Exception ex)
            {
                Logger.LogError($"[HTTP-LISTENER] Error deteniendo servidor: {ex.Message}");
                RaiseServerError("Shutdown", ex.Message, ex, false);
            }
        }

        public override async Task RestartAsync(ServerConfig config)
        {
            Logger.LogInformation("[HTTP-LISTENER] Reiniciando servidor...");
            await StopAsync();
            await StartAsync(config);
        }

        public override ValidationResult ValidateConfiguration(ServerConfig config)
        {
            var errors = new List<string>();
            var warnings = new List<string>();
            var recommendations = new List<string>();

            if (string.IsNullOrWhiteSpace(config.HttpPrefix))
            {
                errors.Add("HttpPrefix no puede estar vacío");
            }
            else if (!config.HttpPrefix.EndsWith("/"))
            {
                errors.Add("HttpPrefix debe terminar con '/'");
            }
            else if (!Uri.TryCreate(config.HttpPrefix, UriKind.Absolute, out var uri))
            {
                errors.Add("HttpPrefix no es una URL válida");
            }

            if (config.MaxConcurrentConnections > Capabilities.MaxConcurrentConnections)
            {
                warnings.Add($"MaxConcurrentConnections excede la capacidad ({Capabilities.MaxConcurrentConnections})");
                recommendations.Add("Considere usar Kestrel para mayor concurrencia");
            }

            if (!config.IsProduction && config.EnableCompression)
            {
                recommendations.Add("HttpListener no soporta compresión nativa, considere usar Kestrel");
            }

            return new ValidationResult
            {
                IsValid = errors.Count == 0,
                Errors = errors.ToArray(),
                Warnings = warnings.ToArray(),
                Recommendations = recommendations.ToArray()
            };
        }

        private async Task AcceptConnectionsAsync(CancellationToken cancellationToken)
        {
            Logger.LogInformation("[HTTP-LISTENER] Iniciando accept loop");

            try
            {
                while (!cancellationToken.IsCancellationRequested && _httpListener.IsListening)
                {
                    try
                    {
                        var context = await _httpListener.GetContextAsync();
                        _ = Task.Run(async () =>
                        {
                            try
                            {
                                await ProcessRequestAsync(context);
                            }
                            catch (Exception ex)
                            {
                                Logger.LogError($"[HTTP-LISTENER] Error procesando request: {ex.Message}");
                                _statistics.ErrorCount++;
                                RaiseServerError("RequestProcessing", ex.Message, ex, false);
                            }
                        }, cancellationToken);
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
                        Logger.LogError($"[HTTP-LISTENER] Error en accept loop: {ex.Message}");
                        RaiseServerError("AcceptLoop", ex.Message, ex, false);
                    }
                }
            }
            catch (OperationCanceledException)
            {
            }

            Logger.LogInformation("[HTTP-LISTENER] Accept loop terminado");
        }

        private async Task ProcessRequestAsync(System.Net.HttpListenerContext context)
        {
            var startTime = DateTime.UtcNow;

            try
            {
                if (context.Request.ContentLength64 > 0)
                {
                    _statistics.TotalBytesReceived += context.Request.ContentLength64;
                }

                RaiseHttpRequest(context);

                _statistics.TotalRequestsHandled++;

                var duration = DateTime.UtcNow - startTime;
                UpdateAverageResponseTime(duration);
            }
            finally
            {
            }
        }

        private void UpdateAverageResponseTime(TimeSpan duration)
        {
            var currentAverage = _statistics.AverageResponseTime.TotalMilliseconds;
            var newAverage = (currentAverage * 0.9) + (duration.TotalMilliseconds * 0.1);
            _statistics.AverageResponseTime = TimeSpan.FromMilliseconds(newAverage);
        }

        protected override long GetCurrentConnections()
        {
            return _statistics.CurrentActiveConnections;
        }

        public override void Dispose()
        {
            if (IsDisposed) return;

            try
            {
                StopAsync().Wait(TimeSpan.FromSeconds(10));
                _httpListener?.Close();
                Logger.LogInformation("[HTTP-LISTENER] HttpListener provider disposed");
            }
            catch (Exception ex)
            {
                Logger.LogError($"[HTTP-LISTENER] Error during disposal: {ex.Message}");
            }

            base.Dispose();
        }
    }
}
