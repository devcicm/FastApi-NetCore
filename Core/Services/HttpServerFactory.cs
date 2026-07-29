using FastApi_NetCore.Core.Interfaces;
using FastApi_NetCore.Core.Performance;
using FastApi_NetCore.Core.Servers;
using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Runtime.InteropServices;

namespace FastApi_NetCore.Core.Services
{
    public class FallbackEventArgs : EventArgs
    {
        public HttpServerType RequestedEngine { get; set; }
        public HttpServerType ActualEngine { get; set; }
        public string Reason { get; set; } = string.Empty;
        public bool IsFatal { get; set; }
        public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    }

    /// <summary>
    /// Factory para crear instancias de servidores HTTP con fallback automático
    /// </summary>
    public class HttpServerFactory : IHttpServerFactory
    {
        private readonly ConcurrentDictionary<HttpServerType, Func<ILoggerService, IHttpServerProvider>> _customProviders;
        private readonly ILoggerService _logger;
        private HttpServerType _activeEngine;
        private bool _isInFallbackMode;
        private readonly List<string> _fallbackHistory = new();

        public event EventHandler<FallbackEventArgs>? OnFallbackTriggered;

        public HttpServerType ActiveEngine => _activeEngine;
        public bool IsInFallbackMode => _isInFallbackMode;
        public IReadOnlyList<string> FallbackHistory => _fallbackHistory.AsReadOnly();

        public HttpServerFactory(ILoggerService logger)
        {
            _logger = logger;
            _customProviders = new ConcurrentDictionary<HttpServerType, Func<ILoggerService, IHttpServerProvider>>();
        }

        /// <summary>
        /// Crea un proveedor de servidor HTTP del tipo especificado
        /// </summary>
        public IHttpServerProvider CreateServer(HttpServerType serverType, ILoggerService logger)
        {
            _logger.LogInformation($"[SERVER-FACTORY] Creando servidor tipo: {serverType}");

            try
            {
                _activeEngine = serverType;
                _isInFallbackMode = false;

                return serverType switch
                {
                    HttpServerType.HttpListener => new HttpListenerServerProvider(logger),

                    HttpServerType.HttpSys => CreateHttpSysServerWithFallback(logger, serverType),

                    HttpServerType.Iocp => new IocpServerProvider(logger),

                    HttpServerType.Custom => CreateCustomServer(serverType, logger),

                    _ => throw new NotSupportedException($"Tipo de servidor no soportado: {serverType}")
                };
            }
            catch (Exception ex)
            {
                _logger.LogError($"[SERVER-FACTORY] Error creando servidor {serverType}: {ex.Message}");
                throw;
            }
        }

        private IHttpServerProvider CreateHttpSysServerWithFallback(ILoggerService logger, HttpServerType requestedType)
        {
            if (!IsWindowsEnvironment())
            {
                return FallbackTo(HttpServerType.HttpListener, requestedType, "HTTP.SYS no disponible en esta plataforma (no es Windows)", logger);
            }

            try
            {
                return new HttpSysServerProvider(logger);
            }
            catch (Exception ex)
            {
                _logger.LogError($"[SERVER-FACTORY] HTTP.SYS falló: {ex.Message}");
                return FallbackTo(HttpServerType.HttpListener, requestedType, $"HTTP.SYS error: {ex.Message}", logger);
            }
        }

        private IHttpServerProvider FallbackTo(HttpServerType fallbackType, HttpServerType requestedType, string reason, ILoggerService logger)
        {
            _isInFallbackMode = true;
            _activeEngine = fallbackType;

            var eventArgs = new FallbackEventArgs
            {
                RequestedEngine = requestedType,
                ActualEngine = fallbackType,
                Reason = reason,
                IsFatal = false,
                Timestamp = DateTime.UtcNow
            };

            _fallbackHistory.Add($"[{DateTime.UtcNow:HH:mm:ss}] {requestedType} → {fallbackType}: {reason}");

            _logger.LogWarning($"[SERVER-FACTORY] FALLBACK: {requestedType} → {fallbackType}. Razón: {reason}");
            OnFallbackTriggered?.Invoke(this, eventArgs);

            return fallbackType switch
            {
                HttpServerType.HttpListener => new HttpListenerServerProvider(logger),
                HttpServerType.Iocp => new IocpServerProvider(logger),
                _ => throw new NotSupportedException($"Fallback a {fallbackType} no soportado")
            };
        }

        /// <summary>
        /// Obtiene todos los tipos de servidor disponibles
        /// </summary>
        public HttpServerType[] GetAvailableServerTypes()
        {
            var availableTypes = new List<HttpServerType>
            {
                HttpServerType.HttpListener // Siempre disponible
            };

            // IOCP siempre disponible
            availableTypes.Add(HttpServerType.Iocp);

            // HTTP.SYS solo en Windows
            if (IsWindowsEnvironment())
            {
                availableTypes.Add(HttpServerType.HttpSys);
            }

            // Agregar tipos personalizados
            foreach (var customType in _customProviders.Keys)
            {
                if (!availableTypes.Contains(customType))
                {
                    availableTypes.Add(customType);
                }
            }

            return availableTypes.ToArray();
        }

        /// <summary>
        /// Obtiene las capacidades de un tipo de servidor sin crear una instancia
        /// </summary>
        public ServerCapabilities GetServerCapabilities(HttpServerType serverType)
        {
            return serverType switch
            {
                HttpServerType.HttpListener => new ServerCapabilities
                {
                    SupportsHttp2 = false,
                    SupportsHttp3 = false,
                    SupportsWebSockets = true,
                    SupportsSSL = true,
                    SupportsCompression = false,
                    MaxConcurrentConnections = 1000,
                    RequiresExternalCertificate = true,
                    SupportedProtocols = new[] { "HTTP/1.0", "HTTP/1.1" }
                },
                
                HttpServerType.Iocp => new ServerCapabilities
                {
                    SupportsHttp2 = true,
                    SupportsHttp3 = false,
                    SupportsWebSockets = true,
                    SupportsSSL = true,
                    SupportsCompression = true,
                    MaxConcurrentConnections = 10000,
                    RequiresExternalCertificate = true,
                    SupportedProtocols = new[] { "HTTP/1.0", "HTTP/1.1", "HTTP/2" }
                },
                
                HttpServerType.HttpSys => new ServerCapabilities
                {
                    SupportsHttp2 = true,
                    SupportsHttp3 = false,
                    SupportsWebSockets = true,
                    SupportsSSL = true,
                    SupportsCompression = true,
                    MaxConcurrentConnections = 100000,
                    RequiresExternalCertificate = true,
                    SupportedProtocols = new[] { "HTTP/1.0", "HTTP/1.1", "HTTP/2" }
                },
                
                HttpServerType.Custom => GetCustomServerCapabilities(serverType),
                
                _ => new ServerCapabilities()
            };
        }

        /// <summary>
        /// Registra un proveedor personalizado de servidor
        /// </summary>
        public void RegisterCustomProvider(HttpServerType serverType, Func<ILoggerService, IHttpServerProvider> factory)
        {
            _customProviders[serverType] = factory;
            _logger.LogInformation($"[SERVER-FACTORY] Proveedor personalizado registrado: {serverType}");
        }

        /// <summary>
        /// Crea un servidor HTTP.SYS (solo Windows)
        /// </summary>
        private IHttpServerProvider CreateHttpSysServer(ILoggerService logger)
        {
            if (!IsWindowsEnvironment())
            {
                _logger.LogWarning("[SERVER-FACTORY] HTTP.SYS no disponible en esta plataforma, usando IOCP como fallback");
                return new IocpServerProvider(logger);
            }

            try
            {
                return new HttpSysServerProvider(logger);
            }
            catch (Exception ex)
            {
                _logger.LogError($"[SERVER-FACTORY] Error creando HTTP.SYS: {ex.Message}");
                _logger.LogWarning("[SERVER-FACTORY] Usando IOCP como fallback");
                return new IocpServerProvider(logger);
            }
        }

        /// <summary>
        /// Verifica si el entorno es Windows
        /// </summary>
        private bool IsWindowsEnvironment()
        {
            try
            {
                return RuntimeInformation.IsOSPlatform(OSPlatform.Windows);
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Crea un servidor personalizado
        /// </summary>
        private IHttpServerProvider CreateCustomServer(HttpServerType serverType, ILoggerService logger)
        {
            if (_customProviders.TryGetValue(serverType, out var factory))
            {
                return factory(logger);
            }

            throw new NotSupportedException($"No hay proveedor personalizado registrado para {serverType}");
        }

        /// <summary>
        /// Obtiene capacidades de servidor personalizado
        /// </summary>
        private ServerCapabilities GetCustomServerCapabilities(HttpServerType serverType)
        {
            // Para servidores personalizados, intentamos crear una instancia temporal
            // y obtener sus capacidades, luego la desechamos
            try
            {
                if (_customProviders.TryGetValue(serverType, out var factory))
                {
                    using var tempServer = factory(_logger);
                    return tempServer.Capabilities;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning($"[SERVER-FACTORY] No se pudieron obtener capacidades para {serverType}: {ex.Message}");
            }

            return new ServerCapabilities(); // Capacidades por defecto
        }

        /// <summary>
        /// Obtiene el mejor tipo de servidor disponible según criterios
        /// </summary>
        public HttpServerType GetRecommendedServerType(bool requiresHttp2 = false, bool requiresHighConcurrency = false, bool isProduction = false)
        {
            var availableTypes = GetAvailableServerTypes();

            if (isProduction)
            {
                if (availableTypes.Contains(HttpServerType.HttpSys))
                {
                    _logger.LogInformation("[SERVER-FACTORY] Production mode: selecting HTTP.SYS (kernel-mode) for maximum performance");
                    return HttpServerType.HttpSys;
                }
                if (requiresHttp2 && availableTypes.Contains(HttpServerType.Iocp))
                {
                    _logger.LogInformation("[SERVER-FACTORY] Production mode: HTTP/2 required, selecting IOCP");
                    return HttpServerType.Iocp;
                }
            }

            if (requiresHttp2 && availableTypes.Contains(HttpServerType.Iocp))
            {
                return HttpServerType.Iocp;
            }

            if (requiresHighConcurrency && availableTypes.Contains(HttpServerType.Iocp))
            {
                return HttpServerType.Iocp;
            }

            return HttpServerType.HttpListener;
        }

        /// <summary>
        /// Obtiene el mejor tipo de servidor basado en el perfil de hardware
        /// </summary>
        public HttpServerType GetRecommendedServerType(HardwarePerformanceProfile profile)
        {
            if (profile.SupportsKernelMode && IsWindowsEnvironment() && availableTypes.Contains(HttpServerType.HttpSys))
            {
                _logger.LogInformation($"[SERVER-FACTORY] Hardware profile {profile.Name} supports kernel-mode, selecting HTTP.SYS");
                return HttpServerType.HttpSys;
            }

            if (profile.Tier >= HardwareTier.Performance && availableTypes.Contains(HttpServerType.Iocp))
            {
                _logger.LogInformation($"[SERVER-FACTORY] Hardware profile {profile.Name} (tier {profile.Tier}), selecting IOCP for high performance");
                return HttpServerType.Iocp;
            }

            _logger.LogInformation($"[SERVER-FACTORY] Hardware profile {profile.Name} (tier {profile.Tier}), selecting HttpListener (compatible mode)");
            return HttpServerType.HttpListener;
        }

        private HttpServerType[] availableTypes => GetAvailableServerTypes();

        /// <summary>
        /// Obtiene información detallada de todos los servidores disponibles
        /// </summary>
        public ServerTypeInfo[] GetServerTypesInfo()
        {
            var availableTypes = GetAvailableServerTypes();
            
            return availableTypes.Select(type => new ServerTypeInfo
            {
                Type = type,
                Name = GetServerTypeName(type),
                Description = GetServerTypeDescription(type),
                Capabilities = GetServerCapabilities(type),
                IsRecommendedForProduction = type == HttpServerType.HttpSys,
                IsEducationalPurpose = type == HttpServerType.HttpListener
            }).ToArray();
        }

        private string GetServerTypeName(HttpServerType type) => type switch
        {
            HttpServerType.HttpListener => "HttpListener (.NET Native)",
            HttpServerType.HttpSys => "HTTP.SYS (Windows Kernel)",
            HttpServerType.Iocp => "IOCP (Portable High-Performance)",
            HttpServerType.Custom => "Custom Server",
            _ => type.ToString()
        };

        private string GetServerTypeDescription(HttpServerType type) => type switch
        {
            HttpServerType.HttpListener => "Servidor HTTP nativo de .NET, portable, fallback por defecto",
            HttpServerType.HttpSys => "Driver HTTP.SYS del kernel de Windows, máximo rendimiento (solo Windows)",
            HttpServerType.Iocp => "I/O Completion Ports portable, alto rendimiento, buena escalabilidad",
            HttpServerType.Custom => "Servidor HTTP personalizado implementado por el usuario",
            _ => "Servidor HTTP genérico"
        };
    }

    /// <summary>
    /// Información detallada de un tipo de servidor
    /// </summary>
    public class ServerTypeInfo
    {
        public HttpServerType Type { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public ServerCapabilities Capabilities { get; set; } = new();
        public bool IsRecommendedForProduction { get; set; }
        public bool IsEducationalPurpose { get; set; }
    }
}