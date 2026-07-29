using FastApi_NetCore.Core.Configuration;
using FastApi_NetCore.Core.Interfaces;
using System;
using System.Net;
using System.Threading;
using System.Threading.Tasks;

namespace FastApi_NetCore.Core.Servers
{
    /// <summary>
    /// Clase base abstracta para proveedores de servidores HTTP
    /// Proporciona lógica común para estadísticas, eventos y ciclo de vida
    /// </summary>
    public abstract class BaseHttpServerProvider : IHttpServerProvider
    {
        protected readonly ILoggerService Logger;
        protected readonly ServerStatistics _statistics;
        protected readonly Timer StatisticsTimer;
        protected CancellationTokenSource? CancellationTokenSource;
        protected bool IsDisposed;

        public abstract string Name { get; }
        public abstract Version Version { get; }
        public abstract HttpServerType ServerType { get; }
        public abstract ServerCapabilities Capabilities { get; }
        public abstract bool IsRunning { get; }
        public abstract string[] ListeningUrls { get; protected set; }

        public ServerStatistics Statistics => _statistics;

        public event Func<System.Net.HttpListenerContext, Task>? OnHttpRequest = null!;
        public event Action<ServerStartedEventArgs>? OnServerStarted;
        public event Action<ServerStoppedEventArgs>? OnServerStopped;
        public event Action<ServerErrorEventArgs>? OnServerError;

        protected BaseHttpServerProvider(ILoggerService logger)
        {
            Logger = logger;
            _statistics = new ServerStatistics
            {
                StartTime = DateTime.UtcNow,
                LastRequestTime = DateTime.UtcNow
            };

            StatisticsTimer = new Timer(
                UpdateStatistics,
                null,
                TimeSpan.FromSeconds(30),
                TimeSpan.FromSeconds(30));

            Logger.LogInformation($"[BASE-SERVER] {GetType().Name} inicializado");
        }

        public abstract Task StartAsync(ServerConfig config);
        public abstract Task StopAsync(TimeSpan? timeout = null);
        public abstract Task RestartAsync(ServerConfig config);
        public abstract ValidationResult ValidateConfiguration(ServerConfig config);

        protected virtual void UpdateStatistics(object? state)
        {
            try
            {
                _statistics.CurrentActiveConnections = GetCurrentConnections();
            }
            catch
            {
            }
        }

        protected abstract long GetCurrentConnections();

        protected virtual void RaiseServerStarted(string[] urls)
        {
            OnServerStarted?.Invoke(new ServerStartedEventArgs
            {
                ServerType = ServerType,
                ListeningUrls = urls,
                StartTime = DateTime.UtcNow,
                Capabilities = Capabilities
            });
        }

        protected virtual void RaiseServerStopped(string reason)
        {
            OnServerStopped?.Invoke(new ServerStoppedEventArgs
            {
                StopTime = DateTime.UtcNow,
                Uptime = _statistics.Uptime,
                Reason = reason,
                FinalStatistics = _statistics
            });
        }

        protected virtual void RaiseServerError(string component, string message, Exception? ex, bool isFatal = false)
        {
            OnServerError?.Invoke(new ServerErrorEventArgs
            {
                Component = component,
                ErrorMessage = message,
                Exception = ex ?? new Exception(message),
                Timestamp = DateTime.UtcNow,
                IsFatal = isFatal
            });
        }

        protected void RaiseHttpRequest(System.Net.HttpListenerContext context)
        {
            _statistics.TotalRequestsHandled++;
            _statistics.LastRequestTime = DateTime.UtcNow;
            OnHttpRequest?.Invoke(context);
        }

        public virtual void Dispose()
        {
            if (IsDisposed) return;

            IsDisposed = true;
            StatisticsTimer?.Dispose();
            CancellationTokenSource?.Cancel();
            CancellationTokenSource?.Dispose();

            GC.SuppressFinalize(this);
        }
    }
}
