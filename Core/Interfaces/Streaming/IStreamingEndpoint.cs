using FastApi_NetCore.Core.Attributes;

namespace FastApi_NetCore.Core.Interfaces.Streaming
{
    public interface IStreamingEndpoint
    {
        string Path { get; }
        StreamingType Type { get; }
        StreamingOptionsAttribute? Options { get; }
    }

    public enum StreamingType
    {
        WebSocket,
        ServerSentEvents
    }
}