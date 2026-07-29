using System;

namespace FastApi_NetCore.Core.Attributes
{
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false)]
    public class WebSocketAttribute : Attribute
    {
        public string Path { get; }
        public string[]? SubProtocols { get; }
        public bool ValidateOrigin { get; set; } = true;
        public bool AllowCrossSite { get; set; } = false;

        public WebSocketAttribute(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("Path cannot be empty", nameof(path));
            Path = path;
        }

        public WebSocketAttribute(string path, params string[] subProtocols)
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("Path cannot be empty", nameof(path));
            Path = path;
            SubProtocols = subProtocols;
        }
    }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false)]
    public class SseAttribute : Attribute
    {
        public string Path { get; }
        public string[]? SupportedEventTypes { get; }
        public int ReconnectDelaySeconds { get; set; } = 3;
        public bool EnableComments { get; set; } = true;

        public SseAttribute(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("Path cannot be empty", nameof(path));
            Path = path;
        }

        public SseAttribute(string path, params string[] supportedEventTypes)
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("Path cannot be empty", nameof(path));
            Path = path;
            SupportedEventTypes = supportedEventTypes;
        }
    }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false)]
    public class StreamingOptionsAttribute : Attribute
    {
        public int BufferSize { get; set; } = 8192;
        public int MaxFrameSize { get; set; } = 65536;
        public int KeepAliveIntervalSeconds { get; set; } = 30;
        public bool EnablePingPong { get; set; } = true;
        public int MaxConnectionsPerTenant { get; set; } = 100;
        public int MessageQueueSize { get; set; } = 100;
        public bool AutoReplyPing { get; set; } = true;
        public int SendTimeoutSeconds { get; set; } = 30;
        public bool MaskClientMessages { get; set; } = false;
    }
}
