using System.Net;
using System.Threading;
using System.Threading.Tasks;
using FastApi_NetCore.Core.Attributes;

namespace FastApi_NetCore.Core.Interfaces.Streaming
{
    public interface ISseHandler
    {
        Task<IStreamingConnection> EstablishConnectionAsync(
            HttpListenerContext context,
            StreamingOptionsAttribute? options = null,
            CancellationToken ct = default);
        
        Task SendEventAsync(
            IStreamingConnection connection,
            string eventId,
            string eventType,
            string data,
            CancellationToken ct = default);
        
        Task SendCommentAsync(
            IStreamingConnection connection,
            string comment,
            CancellationToken ct = default);
    }
}