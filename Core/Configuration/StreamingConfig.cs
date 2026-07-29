namespace FastApi_NetCore.Core.Configuration
{
    public class StreamingConfig
    {
        public bool Enabled { get; set; } = true;
        public WebSocketConfig WebSocket { get; set; } = new();
        public SseConfig SSE { get; set; } = new();
    }

    public class WebSocketConfig
    {
        public bool Enabled { get; set; } = true;
        public int MaxConnectionsPerTenant { get; set; } = 100;
        public int MaxFrameSize { get; set; } = 65536;
        public int PingIntervalSeconds { get; set; } = 30;
        public bool ValidateOrigin { get; set; } = true;
        public bool AllowCrossSite { get; set; } = false;
    }

    public class SseConfig
    {
        public bool Enabled { get; set; } = true;
        public int MaxConnectionsPerTenant { get; set; } = 500;
        public int KeepAliveSeconds { get; set; } = 15;
        public int BufferSize { get; set; } = 8192;
        public int ReconnectDelaySeconds { get; set; } = 3;
    }
}
