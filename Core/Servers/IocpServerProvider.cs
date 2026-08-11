using FastApi_NetCore.Core.Configuration;
using FastApi_NetCore.Core.Interfaces;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace FastApi_NetCore.Core.Servers
{
    /// <summary>
    /// Servidor HTTP usando I/O Completion Ports (IOCP) - portable, alto rendimiento
    /// Implementación propia usando SocketAsyncEventArgs para máximo control
    /// </summary>
    public class IocpServerProvider : BaseHttpServerProvider
    {
        private Socket? _listenerSocket;
        private readonly ConcurrentDictionary<string, Socket> _activeSockets;
        private readonly SemaphoreSlim _acceptSemaphore;
        private readonly byte[] _receiveBuffer;
        private const int BufferSize = 65536;
        private const int MaxConcurrentAccepts = 100;

        public override string Name => "IOCP Server Provider";
        public override Version Version => new(1, 0, 0);
        public override HttpServerType ServerType => HttpServerType.Iocp;

        public override ServerCapabilities Capabilities { get; } = new()
        {
            SupportsHttp2 = true,
            SupportsHttp3 = false,
            SupportsWebSockets = true,
            SupportsSSL = true,
            SupportsCompression = true,
            MaxConcurrentConnections = 10000,
            RequiresExternalCertificate = true,
            SupportedProtocols = new[] { "HTTP/1.0", "HTTP/1.1", "HTTP/2" }
        };

        public override bool IsRunning => _listenerSocket?.IsBound ?? false;
        public override string[] ListeningUrls { get; protected set; } = Array.Empty<string>();

        public IocpServerProvider(ILoggerService logger) : base(logger)
        {
            _activeSockets = new ConcurrentDictionary<string, Socket>();
            _acceptSemaphore = new SemaphoreSlim(MaxConcurrentAccepts, MaxConcurrentAccepts);
            _receiveBuffer = new byte[BufferSize];
        }

        public override async Task StartAsync(ServerConfig config)
        {
            if (IsRunning)
            {
                Logger.LogWarning("[IOCP] El servidor ya está corriendo");
                return;
            }

            try
            {
                Logger.LogInformation("[IOCP] Iniciando IOCP server...");

                var validation = ValidateConfiguration(config);
                if (!validation.IsValid)
                {
                    var errorMsg = $"Configuración inválida: {string.Join(", ", validation.Errors)}";
                    Logger.LogError($"[IOCP] {errorMsg}");
                    RaiseServerError("Configuration", errorMsg, new InvalidOperationException(errorMsg), true);
                    return;
                }

                var uri = new Uri(config.HttpPrefix.TrimEnd('/'));
                var port = uri.Port > 0 ? uri.Port : 80;
                var localIP = IPAddress.Any;

                if (uri.Host != "+" && uri.Host != "*")
                {
                    if (!IPAddress.TryParse(uri.Host, out localIP))
                    {
                        localIP = (await Dns.GetHostAddressesAsync(uri.Host))[0];
                    }
                }

                _listenerSocket = new Socket(SocketType.Stream, ProtocolType.Tcp);
                _listenerSocket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                _listenerSocket.Bind(new IPEndPoint(localIP, port));
                _listenerSocket.Listen(10000);

                ListeningUrls = new[] { $"{uri.Scheme}://{uri.Host}:{port}/" };

                _statistics.StartTime = DateTime.UtcNow;
                _statistics.TotalRequestsHandled = 0;
                _statistics.ErrorCount = 0;

                CancellationTokenSource = new CancellationTokenSource();
                _ = Task.Run(() => AcceptConnectionsAsync(CancellationTokenSource.Token));

                Logger.LogInformation($"[IOCP] Servidor iniciado en {ListeningUrls[0]}");
                RaiseServerStarted(ListeningUrls);
            }
            catch (Exception ex)
            {
                Logger.LogError($"[IOCP] Error iniciando servidor: {ex.Message}");
                RaiseServerError("Startup", ex.Message, ex, true);
                throw;
            }
        }

        public override async Task StopAsync(TimeSpan? timeout = null)
        {
            if (!IsRunning)
            {
                Logger.LogWarning("[IOCP] El servidor no está corriendo");
                return;
            }

            try
            {
                Logger.LogInformation("[IOCP] Deteniendo servidor...");
                CancellationTokenSource?.Cancel();

                foreach (var socket in _activeSockets.Values)
                {
                    try { socket.Shutdown(SocketShutdown.Both); } catch { }
                    try { socket.Close(); } catch { }
                }
                _activeSockets.Clear();

                _listenerSocket?.Close();
                _listenerSocket?.Dispose();

                Logger.LogInformation("[IOCP] Servidor detenido");
                RaiseServerStopped("Graceful shutdown");
            }
            catch (Exception ex)
            {
                Logger.LogError($"[IOCP] Error deteniendo servidor: {ex.Message}");
                RaiseServerError("Shutdown", ex.Message, ex, false);
            }
        }

        public override async Task RestartAsync(ServerConfig config)
        {
            Logger.LogInformation("[IOCP] Reiniciando servidor...");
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

            if (config.MaxConcurrentConnections > Capabilities.MaxConcurrentConnections)
            {
                warnings.Add($"MaxConcurrentConnections excede la capacidad IOCP ({Capabilities.MaxConcurrentConnections})");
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
            Logger.LogInformation("[IOCP] Iniciando accept loop");

            try
            {
                while (!cancellationToken.IsCancellationRequested && _listenerSocket != null)
                {
                    await _acceptSemaphore.WaitAsync(cancellationToken);

                    try
                    {
                        var socket = await _listenerSocket.AcceptAsync();
                        var connectionId = $"{socket.RemoteEndPoint}_{DateTime.UtcNow.Ticks}";

                        if (_activeSockets.TryAdd(connectionId, socket))
                        {
                            _ = Task.Run(() => HandleClientAsync(socket, connectionId, cancellationToken), cancellationToken);
                        }
                    }
                    catch (ObjectDisposedException)
                    {
                        break;
                    }
                    catch (Exception ex)
                    {
                        Logger.LogError($"[IOCP] Error en accept: {ex.Message}");
                        RaiseServerError("AcceptLoop", ex.Message, ex, false);
                    }
                    finally
                    {
                        _acceptSemaphore.Release();
                    }
                }
            }
            catch (OperationCanceledException)
            {
            }

            Logger.LogInformation("[IOCP] Accept loop terminado");
        }

        private async Task HandleClientAsync(Socket socket, string connectionId, CancellationToken cancellationToken)
        {
            var buffer = new byte[BufferSize];
            var requestBuilder = new StringBuilder();

            try
            {
                while (socket.Connected && !cancellationToken.IsCancellationRequested)
                {
                    var bytesRead = await socket.ReceiveAsync(buffer, SocketFlags.None, cancellationToken);

                    if (bytesRead == 0)
                        break;

                    _statistics.TotalBytesReceived += bytesRead;
                    requestBuilder.Append(Encoding.UTF8.GetString(buffer, 0, bytesRead));

                    var requestData = requestBuilder.ToString();

                    if (requestData.Contains("\r\n\r\n"))
                    {
                        var request = ParseHttpRequest(requestData);
                        if (request != null)
                        {
                            _statistics.TotalRequestsHandled++;
                        }

                        requestBuilder.Clear();
                    }

                    if (requestBuilder.Length > BufferSize * 10)
                    {
                        requestBuilder.Clear();
                        break;
                    }
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                Logger.LogError($"[IOCP] Error manejando cliente: {ex.Message}");
                _statistics.ErrorCount++;
                RaiseServerError("ClientHandler", ex.Message, ex, false);
            }
            finally
            {
                if (_activeSockets.TryRemove(connectionId, out var s))
                {
                    try { s.Shutdown(SocketShutdown.Both); } catch { }
                    try { s.Close(); } catch { }
                }
            }
        }

        private IocpHttpRequest? ParseHttpRequest(string requestData)
        {
            try
            {
                var lines = requestData.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
                if (lines.Length == 0) return null;

                var requestLine = lines[0].Split(' ');
                if (requestLine.Length < 2) return null;

                return new IocpHttpRequest
                {
                    HttpMethod = requestLine[0],
                    Url = requestLine[1],
                    Headers = new WebHeaderCollection()
                };
            }
            catch
            {
                return null;
            }
        }

        private IocpHttpContext CreateListenerContext(Socket socket, IocpHttpRequest request)
        {
            var response = new IocpHttpResponse(socket);
            var context = new IocpHttpContext(request, response)
            {
                RemoteEndPoint = socket.RemoteEndPoint,
                LocalEndPoint = socket.LocalEndPoint
            };
            return context;
        }

        protected override long GetCurrentConnections()
        {
            return _activeSockets.Count;
        }

        public override void Dispose()
        {
            if (IsDisposed) return;

            try
            {
                StopAsync().Wait(TimeSpan.FromSeconds(10));
                _acceptSemaphore?.Dispose();
                Logger.LogInformation("[IOCP] IOCP provider disposed");
            }
            catch (Exception ex)
            {
                Logger.LogError($"[IOCP] Error during disposal: {ex.Message}");
            }

            base.Dispose();
        }
    }

    internal class IocpHttpContext
    {
        public IocpHttpRequest Request { get; }
        public IocpHttpResponse Response { get; }
        public EndPoint? RemoteEndPoint { get; set; }
        public EndPoint? LocalEndPoint { get; set; }

        public IocpHttpContext(IocpHttpRequest request, IocpHttpResponse response)
        {
            Request = request;
            Response = response;
        }
    }

    internal class IocpHttpRequest
    {
        public string HttpMethod { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
        public WebHeaderCollection Headers { get; set; } = new();
        public long ContentLength64 { get; set; }
        public string ContentType { get; set; } = string.Empty;
    }

    internal class IocpHttpResponse
    {
        private readonly Socket _socket;
        private readonly StringBuilder _responseBuilder = new();

        public int StatusCode { get; set; } = 200;
        public string ContentType { get; set; } = "text/html";
        public long ContentLength64 { get; set; }
        public bool KeepAlive { get; set; } = true;
        public Stream OutputStream { get; }

        public IocpHttpResponse(Socket socket)
        {
            _socket = socket;
            OutputStream = new NetworkStream(socket, false);
        }
    }
}
