using System.Net;
using System.Threading;
using System.Threading.Tasks;
using FastApi_NetCore.Core.Attributes;

namespace FastApi_NetCore.Core.Interfaces.Streaming
{
    public interface IWebSocketHandler
    {
        Task<IStreamingConnection> AcceptConnectionAsync(
            HttpListenerContext context,
            StreamingOptionsAttribute? options = null,
            CancellationToken ct = default);
    }
}