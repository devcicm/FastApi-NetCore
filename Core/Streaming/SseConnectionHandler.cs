using System;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using FastApi_NetCore.Core.Attributes;
using FastApi_NetCore.Core.Interfaces;
using FastApi_NetCore.Core.Interfaces.Streaming;
using Microsoft.Extensions.Logging;

namespace FastApi_NetCore.Core.Streaming
{
    public class SseConnectionHandler : ISseHandler
    {
        private readonly ILoggerService _logger;
        private readonly SseEventFormatter _formatter;
        private readonly IConnectionRegistry _registry;

        public SseConnectionHandler(
            ILoggerService logger,
            SseEventFormatter formatter,
            IConnectionRegistry registry)
        {
            _logger = logger;
            _formatter = formatter;
            _registry = registry;
        }

        public async Task<IStreamingConnection> EstablishConnectionAsync(
            HttpListenerContext context,
            StreamingOptionsAttribute? options = null,
            CancellationToken ct = default)
        {
            var request = context.Request;
            var response = context.Response;

            response.StatusCode = 200;
            response.ProtocolVersion = HttpVersion.Version11;
            response.Headers["Content-Type"] = "text/event-stream";
            response.Headers["Cache-Control"] = "no-cache";
            response.Headers["Connection"] = "keep-alive";
            response.Headers["Access-Control-Allow-Credentials"] = "true";
            response.Headers["Access-Control-Allow-Origin"] = "*";
            response.Headers["X-Accel-Buffering"] = "no";

            await response.OutputStream.FlushAsync(ct);

            var connection = new StreamingConnection(
                connectionId: Guid.NewGuid().ToString(),
                type: StreamingType.ServerSentEvents,
                outputStream: response.OutputStream,
                options: options,
                logger: _logger);

            await _registry.RegisterAsync(connection);

            _logger.LogInformation($"[SSE] Connection established: {connection.ConnectionId} from {context.Request.RemoteEndPoint}");

            return connection;
        }

        public async Task SendEventAsync(
            IStreamingConnection connection,
            string eventId,
            string eventType,
            string data,
            CancellationToken ct = default)
        {
            if (connection.State != StreamingConnectionState.Connected)
            {
                _logger.LogWarning($"[SSE] Cannot send event to non-connected connection: {connection.ConnectionId}");
                return;
            }

            try
            {
                using var writer = new StreamWriter(connection.OutputStream, Encoding.UTF8, leaveOpen: true);
                await _formatter.FormatEventAsync(eventId, eventType, data, writer);
            }
            catch (Exception ex)
            {
                _logger.LogError($"[SSE] Error sending event: {ex.Message}");
                throw;
            }
        }

        public async Task SendCommentAsync(
            IStreamingConnection connection,
            string comment,
            CancellationToken ct = default)
        {
            if (connection.State != StreamingConnectionState.Connected)
            {
                _logger.LogWarning($"[SSE] Cannot send comment to non-connected connection: {connection.ConnectionId}");
                return;
            }

            try
            {
                using var writer = new StreamWriter(connection.OutputStream, Encoding.UTF8, leaveOpen: true);
                await _formatter.FormatCommentAsync(comment, writer);
            }
            catch (Exception ex)
            {
                _logger.LogError($"[SSE] Error sending comment: {ex.Message}");
                throw;
            }
        }
    }
}
