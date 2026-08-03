using System;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using FastApi_NetCore.Core.Attributes;
using FastApi_NetCore.Core.Extensions;
using FastApi_NetCore.Core.Interfaces;
using FastApi_NetCore.Core.Interfaces.Streaming;

namespace FastApi_NetCore.Handlers.Gateway
{
    /// <summary>
    /// Restricted HTTP contract for the shared VCloud gateway.
    /// The API key determines the tenant; callers cannot select another tenant.
    /// </summary>
    [RateLimit(120, 60)]
    internal sealed class RealtimeGatewayHandlers
    {
        private static readonly Regex ChannelPattern = new("^[a-zA-Z0-9._:-]{1,128}$", RegexOptions.Compiled);
        private readonly IConnectionRegistry _connections;
        private readonly IHttpResponseHandler _responses;

        public RealtimeGatewayHandlers(IConnectionRegistry connections, IHttpResponseHandler responses)
        {
            _connections = connections;
            _responses = responses;
        }

        [RouteConfiguration("/v1/gateway/health", HttpMethodType.GET)]
        internal Task Health(HttpListenerContext context)
        {
            return _responses.SendAsync(context, new
            {
                status = "healthy",
                service = "vcloud-realtime-gateway",
                activeConnections = _connections.ConnectionCount,
                timestamp = DateTime.UtcNow
            }, true);
        }

        [RouteConfiguration("/v1/gateway/publish", HttpMethodType.POST)]
        internal async Task Publish(HttpListenerContext context)
        {
            var apiKey = context.GetFeature<ApiKeyInfo>();
            if (apiKey == null || string.IsNullOrWhiteSpace(apiKey.TenantId))
            {
                await _responses.SendErrorAsync(context, "Tenant-bound API key is required", HttpStatusCode.Forbidden);
                return;
            }

            var request = await context.GetModelAsync<PublishRequest>();
            if (request == null || string.IsNullOrWhiteSpace(request.Channel) || request.Data.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
            {
                await _responses.SendErrorAsync(context, "channel and data are required", HttpStatusCode.BadRequest);
                return;
            }

            if (!ChannelPattern.IsMatch(request.Channel))
            {
                await _responses.SendErrorAsync(context, "channel contains unsupported characters", HttpStatusCode.BadRequest);
                return;
            }

            var payload = JsonSerializer.Serialize(new
            {
                type = "event",
                channel = request.Channel,
                data = request.Data,
                tenantId = apiKey.TenantId,
                timestamp = DateTime.UtcNow
            });

            var recipients = (await _connections.GetConnectionsByTenantAsync(apiKey.TenantId))
                .Where(connection => connection.State == StreamingConnectionState.Connected)
                .ToArray();

            foreach (var connection in recipients)
            {
                await connection.SendTextAsync(payload);
            }

            await _responses.SendAsync(context, new
            {
                accepted = true,
                tenantId = apiKey.TenantId,
                channel = request.Channel,
                delivered = recipients.Length,
                timestamp = DateTime.UtcNow
            }, true);
        }

        internal sealed class PublishRequest
        {
            public string Channel { get; set; } = string.Empty;
            public JsonElement Data { get; set; }
        }
    }
}
