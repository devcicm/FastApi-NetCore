using FastApi_NetCore.Core.Interfaces;
using System;
using System.Runtime.InteropServices;

namespace FastApi_NetCore.Core.Servers
{
    /// <summary>
    /// Selector automático de motor HTTP según plataforma y requisitos
    /// Implementa Strategy Pattern para selección de servidor
    /// </summary>
    public static class ServerEngineSelector
    {
        /// <summary>
        /// Selecciona el mejor tipo de servidor según criterios
        /// </summary>
        /// <param name="isProduction">Indica si es entorno de producción</param>
        /// <param name="requiresHttp2">Requiere soporte HTTP/2</param>
        /// <param name="requiresHighConcurrency">Requiere alta concurrencia</param>
        /// <param name="forceType">Fuerza un tipo específico (null para automático)</param>
        /// <returns>Tipo de servidor recomendado</returns>
        public static HttpServerType Select(
            bool isProduction = false,
            bool requiresHttp2 = false,
            bool requiresHighConcurrency = false,
            HttpServerType? forceType = null)
        {
            if (forceType.HasValue)
            {
                return forceType.Value;
            }

            var isWindows = RuntimeInformation.IsOSPlatform(OSPlatform.Windows);

            Console.WriteLine($"[ENGINE-SELECTOR] Selecting server engine:");
            Console.WriteLine($"[ENGINE-SELECTOR]   Platform: {(isWindows ? "Windows" : "Non-Windows")}");
            Console.WriteLine($"[ENGINE-SELECTOR]   Production: {isProduction}");
            Console.WriteLine($"[ENGINE-SELECTOR]   HTTP/2 Required: {requiresHttp2}");
            Console.WriteLine($"[ENGINE-SELECTOR]   High Concurrency: {requiresHighConcurrency}");

            var selectedEngine = SelectEngine(isWindows, isProduction, requiresHttp2, requiresHighConcurrency);

            Console.WriteLine($"[ENGINE-SELECTOR]   Selected: {selectedEngine}");

            return selectedEngine;
        }

        private static HttpServerType SelectEngine(
            bool isWindows,
            bool isProduction,
            bool requiresHttp2,
            bool requiresHighConcurrency)
        {
            // Windows en producción con HTTP/2 → HTTP.SYS (mejor rendimiento)
            if (isWindows && isProduction && requiresHttp2)
            {
                return HttpServerType.HttpSys;
            }

            // Windows pero no requiere HTTP/2 específico → HTTP.SYS sigue siendo buena opción
            if (isWindows && isProduction)
            {
                return HttpServerType.HttpSys;
            }

            // Alta concurrencia → IOCP (buena escalabilidad portable)
            if (requiresHighConcurrency && !isWindows)
            {
                return HttpServerType.Iocp;
            }

            // Requiere HTTP/2 → Kestrel (soporta HTTP/2 y HTTP/3)
            if (requiresHttp2)
            {
                return HttpServerType.Kestrel;
            }

            // Producción pero no Windows → Kestrel
            if (isProduction && !isWindows)
            {
                return HttpServerType.Kestrel;
            }

            // Alta concurrencia en Windows → IOCP
            if (requiresHighConcurrency && isWindows)
            {
                return HttpServerType.Iocp;
            }

            // Default fallback → HttpListener (más portable, debugging fácil)
            return HttpServerType.HttpListener;
        }

        /// <summary>
        /// Obtiene una descripción del motor seleccionado
        /// </summary>
        public static string GetEngineDescription(HttpServerType engineType)
        {
            return engineType switch
            {
                HttpServerType.HttpListener =>
                    "HttpListener: Servidor .NET nativo, portable, ideal para desarrollo y debugging. " +
                    "Limitado a ~1000 conexiones concurrentes.",

                HttpServerType.Kestrel =>
                    "Kestrel: Servidor ASP.NET Core, portable, soporta HTTP/2 y HTTP/3. " +
                    "Excelente para producción cross-platform.",

                HttpServerType.HttpSys =>
                    "HTTP.SYS: Driver del kernel de Windows, máximo rendimiento. " +
                    "Solo disponible en Windows, ideal para producción en Windows Server.",

                HttpServerType.Iocp =>
                    "IOCP: I/O Completion Ports implementación propia, portable, alto rendimiento. " +
                    "Buena escalabilidad en Windows y Linux.",

                HttpServerType.Custom =>
                    "Custom: Servidor personalizado registrado por el usuario.",

                _ => "Motor de servidor desconocido"
            };
        }

        /// <summary>
        /// Valida si el motor seleccionado es apropiado para el entorno
        /// </summary>
        public static (bool IsValid, string Warning) ValidateForEnvironment(
            HttpServerType engineType,
            bool isProduction)
        {
            var isWindows = RuntimeInformation.IsOSPlatform(OSPlatform.Windows);

            if (engineType == HttpServerType.HttpSys && !isWindows)
            {
                return (false, "HTTP.SYS no está disponible en sistemas no-Windows. Se usará fallback IOCP.");
            }

            if (engineType == HttpServerType.HttpListener && isProduction)
            {
                return (true, "HttpListener no es óptimo para producción. Considere Kestrel o IOCP para mejor rendimiento.");
            }

            if (engineType == HttpServerType.Iocp && isProduction)
            {
                return (true, "IOCP es una buena opción para producción.");
            }

            return (true, string.Empty);
        }

        /// <summary>
        /// Obtiene los motivos de selección del motor
        /// </summary>
        public static string GetSelectionRationale(HttpServerType engineType, bool isProduction = false, bool requiresHighConcurrency = false)
        {
            var isWindows = RuntimeInformation.IsOSPlatform(OSPlatform.Windows);

            return engineType switch
            {
                HttpServerType.HttpListener =>
                    isProduction
                        ? "Seleccionado como fallback para producción no-Windows"
                        : "Seleccionado como opción portable para desarrollo",

                HttpServerType.HttpSys =>
                    "Seleccionado como mejor opción para Windows producción",

                HttpServerType.Iocp =>
                    requiresHighConcurrency
                        ? "Seleccionado por su alta escalabilidad"
                        : "Seleccionado como fallback portable de alto rendimiento",

                _ => "Motivo de selección desconocido"
            };
        }
    }
}
