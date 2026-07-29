using System;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using FastApi_NetCore.Core.Interfaces;
using FastApi_NetCore.Core.Interfaces.Streaming;
using Microsoft.Extensions.Logging;

namespace FastApi_NetCore.Core.Streaming
{
    public class WebSocketHandshake
    {
        private const string WebSocketVersion = "13";
        private const string MagicString = "258EAFA5-E914-47DA-95CA-C5AB0DC85B11";
        
        private readonly ILoggerService _logger;

        public WebSocketHandshake(ILoggerService logger)
        {
            _logger = logger;
        }

        public async Task<bool> TryAcceptAsync(
            HttpListenerContext context,
            string[]? allowedSubProtocols = null,
            CancellationToken ct = default)
        {
            var request = context.Request;
            var response = context.Response;

            if (!ValidateHandshakeRequest(request, out var error))
            {
                _logger.LogWarning($"[WS-HANDSHAKE] Invalid handshake: {error}");
                await SendErrorResponseAsync(response, 400, error);
                return false;
            }

            var webSocketKey = request.Headers["Sec-WebSocket-Key"];
            var subProtocol = SelectSubProtocol(request.Headers["Sec-WebSocket-Protocol"], allowedSubProtocols);

            if (!TryCreateAcceptKey(webSocketKey, out var acceptKey, out var keyError))
            {
                _logger.LogWarning($"[WS-HANDSHAKE] Key validation failed: {keyError}");
                await SendErrorResponseAsync(response, 400, keyError);
                return false;
            }

            response.StatusCode = 101;
            response.Headers["Upgrade"] = "websocket";
            response.Headers["Sec-WebSocket-Accept"] = acceptKey;

            if (!string.IsNullOrEmpty(subProtocol))
            {
                response.Headers["Sec-WebSocket-Protocol"] = subProtocol;
            }

            try
            {
                await response.OutputStream.FlushAsync(ct);
                // DON'T close the response - the WebSocket protocol operates on raw TCP after this
                // The HandleWebSocketConnectionAsync needs the OutputStream to remain open
                
                _logger.LogInformation($"[WS-HANDSHAKE] Successfully upgraded connection {context.Request.RemoteEndPoint} to WebSocket");
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError($"[WS-HANDSHAKE] Error completing handshake: {ex.Message}");
                return false;
            }
        }

        private bool ValidateHandshakeRequest(HttpListenerRequest request, out string error)
        {
            error = string.Empty;

            if (request.HttpMethod != "GET")
            {
                error = "Method must be GET";
                return false;
            }

            var upgrade = request.Headers["Upgrade"];
            if (string.IsNullOrEmpty(upgrade) || !upgrade.Equals("websocket", StringComparison.OrdinalIgnoreCase))
            {
                error = "Upgrade header must be 'websocket'";
                return false;
            }

            var connection = request.Headers["Connection"];
            if (string.IsNullOrEmpty(connection) || !connection.Contains("Upgrade", StringComparison.OrdinalIgnoreCase))
            {
                error = "Connection header must contain 'Upgrade'";
                return false;
            }

            var key = request.Headers["Sec-WebSocket-Key"];
            if (string.IsNullOrEmpty(key))
            {
                error = "Sec-WebSocket-Key header is required";
                return false;
            }

            if (!IsValidWebSocketKey(key))
            {
                error = "Invalid Sec-WebSocket-Key format";
                return false;
            }

            var version = request.Headers["Sec-WebSocket-Version"];
            if (!string.IsNullOrEmpty(version) && version != WebSocketVersion)
            {
                error = $"Unsupported WebSocket version. Supported: {WebSocketVersion}";
                return false;
            }

            return true;
        }

        private bool IsValidWebSocketKey(string key)
        {
            if (string.IsNullOrEmpty(key))
                return false;

            try
            {
                var decodedKey = Convert.FromBase64String(key);
                return decodedKey.Length == 16;
            }
            catch
            {
                return false;
            }
        }

        private bool TryCreateAcceptKey(string clientKey, out string acceptKey, out string error)
        {
            acceptKey = string.Empty;
            error = string.Empty;

            try
            {
                var combinedKey = clientKey + MagicString;
                using var sha1 = SHA1.Create();
                var hash = sha1.ComputeHash(Encoding.UTF8.GetBytes(combinedKey));
                acceptKey = Convert.ToBase64String(hash);
                return true;
            }
            catch (Exception ex)
            {
                error = $"Failed to create accept key: {ex.Message}";
                return false;
            }
        }

        private string? SelectSubProtocol(string? clientProtocols, string[]? allowedProtocols)
        {
            if (string.IsNullOrEmpty(clientProtocols) || allowedProtocols == null || allowedProtocols.Length == 0)
                return null;

            var clientList = clientProtocols.Split(',', StringSplitOptions.RemoveEmptyEntries);

            foreach (var allowed in allowedProtocols)
            {
                foreach (var client in clientList)
                {
                    if (client.Trim().Equals(allowed, StringComparison.OrdinalIgnoreCase))
                    {
                        return allowed;
                    }
                }
            }

            return null;
        }

        private async Task SendErrorResponseAsync(HttpListenerResponse response, int statusCode, string reason)
        {
            try
            {
                response.StatusCode = statusCode;
                response.ContentType = "text/plain";
                var body = Encoding.UTF8.GetBytes(reason);
                await response.OutputStream.WriteAsync(body, 0, body.Length);
                response.Close();
            }
            catch
            {
            }
        }
    }
}
