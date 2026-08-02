namespace FastApi_NetCore.Tests.StreamingTestClient
{
    public enum StreamingProtocol
    {
        WebSocket,
        SSE
    }

    public class StreamingTestConfig
    {
        public string BaseUrl { get; set; } = "http://localhost:15099";
        public string WsPath { get; set; } = "/ws/echo";
        public string SsePath { get; set; } = "/sse/events";
        public int ConnectionCount { get; set; } = 5;
        public int TestDurationSeconds { get; set; } = 240;
        public int HeartbeatIntervalMs { get; set; } = 30000;
        public bool SendHeartbeats { get; set; } = true;
        public bool QuietMode { get; set; } = false;
        public string JsonOutputPath { get; set; } = "";
    }

    public class ConnectionReport
    {
        public string ConnectionId { get; set; } = "";
        public StreamingProtocol Protocol { get; set; }
        public DateTime ConnectedAt { get; set; }
        public DateTime? DisconnectedAt { get; set; }
        public int MessagesReceived { get; set; }
        public int HeartbeatsSent { get; set; }
        public int? CloseCode { get; set; }
        public string? DisconnectReason { get; set; }
        public TimeSpan Duration => DisconnectedAt.HasValue
            ? DisconnectedAt.Value - ConnectedAt
            : DateTime.UtcNow - ConnectedAt;
        public bool IsAlive => !DisconnectedAt.HasValue || (DateTime.UtcNow - DisconnectedAt.Value).TotalSeconds < 5;
    }

    public class StreamingTestResults
    {
        public DateTime TestStartedAt { get; set; }
        public DateTime TestEndedAt { get; set; }
        public TimeSpan TotalDuration { get; set; }
        public int TotalConnectionsAttempted { get; set; }
        public int TotalConnectionsEstablished { get; set; }
        public int TotalConnectionsSurvived { get; set; }
        public int TotalMessagesReceived { get; set; }
        public int TotalHeartbeatsSent { get; set; }
        public List<ConnectionReport> ConnectionReports { get; set; } = new();
        public Dictionary<string, int> DisconnectReasons { get; set; } = new();
        public double AverageConnectionDurationSeconds => ConnectionReports.Any()
            ? ConnectionReports.Average(r => r.Duration.TotalSeconds)
            : 0;
        public double SurvivalRate => TotalConnectionsEstablished > 0
            ? (double)TotalConnectionsSurvived / TotalConnectionsEstablished * 100
            : 0;
        public string CloudflareNote { get; set; } =
            "Heartbeats < 100s (Cloudflare Proxy Read Timeout). Recommended 30-45s. " +
            "See Guia_KeepAlive_Cloudflare_WS_SSE_gRPC_TCP for details.";
    }
}
