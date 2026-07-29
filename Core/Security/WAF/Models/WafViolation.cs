namespace FastApi_NetCore.Core.Security.WAF.Models
{
    public class WafViolation
    {
        public string RuleId { get; set; } = string.Empty;
        public string RuleName { get; set; } = string.Empty;
        public WafViolationType Type { get; set; }
        public WafSeverity Severity { get; set; }
        public string Message { get; set; } = string.Empty;
        public string? MatchedValue { get; set; }
        public string TargetField { get; set; } = string.Empty;
        public string ClientIp { get; set; } = string.Empty;
        public string RequestPath { get; set; } = string.Empty;
        public string? CorrelationId { get; set; }
        public DateTimeOffset Timestamp { get; set; } = DateTimeOffset.UtcNow;
        public string Action { get; set; } = "Log";
        public string? RequestId { get; set; }
    }

    public class WafRule
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public WafViolationType Type { get; set; }
        public WafSeverity Severity { get; set; }
        public List<string> Patterns { get; set; } = new();
        public List<string> TargetFields { get; set; } = new();
        public string Action { get; set; } = "Log";
        public bool IsEnabled { get; set; } = true;
    }

    public class WafStatistics
    {
        public long TotalRequests { get; set; }
        public long BlockedRequests { get; set; }
        public long ViolationsDetected { get; set; }
        public Dictionary<WafViolationType, long> ViolationsByType { get; set; } = new();
        public Dictionary<WafSeverity, long> ViolationsBySeverity { get; set; } = new();
        public Dictionary<string, long> TopBlockedIps { get; set; } = new();
        public DateTimeOffset StartTime { get; set; } = DateTimeOffset.UtcNow;
        public TimeSpan Uptime => DateTimeOffset.UtcNow - StartTime;
    }

    public class WafConfig
    {
        public bool Enabled { get; set; } = true;
        public bool BlockOnCritical { get; set; } = true;
        public int MaxViolationsPerRequest { get; set; } = 5;
        public int ViolationsHistorySize { get; set; } = 1000;
        public bool EnableIpTracking { get; set; } = true;
        public int IpBlockingThreshold { get; set; } = 10;
        public TimeSpan IpBlockingDuration { get; set; } = TimeSpan.FromMinutes(5);
    }

    public enum WafViolationType
    {
        None,
        SqlInjection,
        Xss,
        PathTraversal,
        CommandInjection,
        TemplateInjection,
        LdapInjection,
        XmlInjection,
        SizeLimit,
        SuspiciousUserAgent,
        Reconnaissance,
        Custom
    }

    public enum WafSeverity
    {
        Low,
        Medium,
        High,
        Critical
    }
}
