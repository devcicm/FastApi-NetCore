using System;
using System.Text.Json;
using System.Threading.Tasks;
using FastApi_NetCore.Core.Attributes;
using FastApi_NetCore.Core.Interfaces;
using FastApi_NetCore.Core.Interfaces.Streaming;
using FastApi_NetCore.Core.Streaming;

namespace FastApi_NetCore.Handlers.Gateway
{
    /// <summary>
    /// Tenant-bound, server-to-client event stream for the shared realtime gateway.
    /// Client messages are intentionally ignored; producers use the authenticated HTTP publish contract.
    /// </summary>
    [WebSocket("/ws/v1")]
    [StreamingOptions(BufferSize = 8192, MaxFrameSize = 65536, KeepAliveIntervalSeconds = 30)]
    internal sealed class GatewayWebSocketHandler : BaseStreamingHandler
    {
        public GatewayWebSocketHandler(ILoggerService logger, IConnectionRegistry connectionRegistry)
            : base(logger, connectionRegistry)
        {
        }

        public override async Task OnConnectedAsync(IStreamingConnection connection)
        {
            await base.OnConnectedAsync(connection);
            await connection.SendTextAsync(JsonSerializer.Serialize(new
            {
                type = "connected",
                connectionId = connection.ConnectionId,
                tenantId = connection.TenantId,
                timestamp = DateTime.UtcNow
            }));
        }

        public override async Task OnMessageReceivedAsync(IStreamingConnection connection, string message)
        {
            await connection.SendTextAsync("{\"type\":\"error\",\"code\":\"read_only\"}");
        }
    }
}
