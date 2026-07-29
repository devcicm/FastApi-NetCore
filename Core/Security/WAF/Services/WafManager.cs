using System.Collections.Concurrent;
using FastApi_NetCore.Core.Interfaces;
using FastApi_NetCore.Core.Security.WAF.Contracts;
using FastApi_NetCore.Core.Security.WAF.Models;

namespace FastApi_NetCore.Core.Security.WAF.Services
{
    public class WafManager : IWafManager
    {
        private readonly WafConfig _config;
        private readonly ILoggerService _logger;
        private readonly ConcurrentDictionary<string, long> _ipViolationCounts = new();
        private readonly ConcurrentDictionary<WafViolationType, long> _violationsByType = new();
        private readonly ConcurrentDictionary<WafSeverity, long> _violationsBySeverity = new();
        private readonly ConcurrentDictionary<string, long> _topBlockedIps = new();
        private readonly List<WafViolation> _recentViolations = new();
        private readonly object _lock = new();
        private long _totalRequests;
        private long _blockedRequests;
        private long _violationsDetected;
        private readonly DateTimeOffset _startTime = DateTimeOffset.UtcNow;

        public bool IsEnabled => _config.Enabled;

        public WafManager(WafConfig config, ILoggerService logger)
        {
            _config = config;
            _logger = logger;
        }

        public void ReportViolation(WafViolation violation)
        {
            if (!IsEnabled) return;

            lock (_lock)
            {
                _violationsDetected++;
                _violationsByType.AddOrUpdate(violation.Type, 1, (_, count) => count + 1);
                _violationsBySeverity.AddOrUpdate(violation.Severity, 1, (_, count) => count + 1);

                if (_config.EnableIpTracking && !string.IsNullOrEmpty(violation.ClientIp))
                {
                    _ipViolationCounts.AddOrUpdate(violation.ClientIp, 1, (_, count) => count + 1);
                    UpdateTopBlockedIps(violation.ClientIp);
                }

                _recentViolations.Add(violation);
                if (_recentViolations.Count > _config.ViolationsHistorySize)
                {
                    _recentViolations.RemoveAt(0);
                }

                if (violation.Action == "Block" || (violation.Severity == WafSeverity.Critical && _config.BlockOnCritical))
                {
                    _blockedRequests++;
                }

                LogViolation(violation);
            }
        }

        public WafStatistics GetStatistics()
        {
            lock (_lock)
            {
                return new WafStatistics
                {
                    TotalRequests = _totalRequests,
                    BlockedRequests = _blockedRequests,
                    ViolationsDetected = _violationsDetected,
                    ViolationsByType = new Dictionary<WafViolationType, long>(_violationsByType),
                    ViolationsBySeverity = new Dictionary<WafSeverity, long>(_violationsBySeverity),
                    TopBlockedIps = new Dictionary<string, long>(_topBlockedIps.Take(10).ToDictionary(kvp => kvp.Key, kvp => kvp.Value)),
                    StartTime = _startTime
                };
            }
        }

        public void ResetStatistics()
        {
            lock (_lock)
            {
                _totalRequests = 0;
                _blockedRequests = 0;
                _violationsDetected = 0;
                _violationsByType.Clear();
                _violationsBySeverity.Clear();
                _topBlockedIps.Clear();
                _recentViolations.Clear();
                _ipViolationCounts.Clear();
            }

            _logger.LogInformation("[WAF] Statistics reset");
        }

        public IReadOnlyList<WafViolation> GetRecentViolations(int count = 100)
        {
            lock (_lock)
            {
                return _recentViolations.TakeLast(count).ToList().AsReadOnly();
            }
        }

        public void IncrementRequestCount()
        {
            Interlocked.Increment(ref _totalRequests);
        }

        private void UpdateTopBlockedIps(string clientIp)
        {
            var count = _ipViolationCounts.GetValueOrDefault(clientIp, 0);
            _topBlockedIps.AddOrUpdate(clientIp, count, (_, _) => count);

            if (_topBlockedIps.Count > 10)
            {
                var lowest = _topBlockedIps.OrderBy(kvp => kvp.Value).First();
                _topBlockedIps.TryRemove(lowest.Key, out _);
            }

            _topBlockedIps[clientIp] = count;
        }

        private void LogViolation(WafViolation violation)
        {
            var logMessage = $"[WAF] Violation detected:\n" +
                $"       Rule: {violation.RuleName} ({violation.RuleId})\n" +
                $"       Type: {violation.Type}\n" +
                $"       Severity: {violation.Severity}\n" +
                $"       Client IP: {violation.ClientIp}\n" +
                $"       Path: {violation.RequestPath}\n" +
                $"       Target: {violation.TargetField}\n" +
                $"       Action: {violation.Action}";

            if (!string.IsNullOrEmpty(violation.MatchedValue))
            {
                logMessage += $"\n       Matched: {violation.MatchedValue}";
            }

            switch (violation.Severity)
            {
                case WafSeverity.Critical:
                    _logger.LogError(logMessage);
                    break;
                case WafSeverity.High:
                    _logger.LogWarning(logMessage);
                    break;
                default:
                    _logger.LogInformation(logMessage);
                    break;
            }
        }
    }

    public class WafRuleProvider : IWafRuleProvider
    {
        private readonly Dictionary<string, WafRule> _rules;

        public WafRuleProvider()
        {
            _rules = InitializeRules();
        }

        public IEnumerable<WafRule> GetRules() => _rules.Values.Where(r => r.IsEnabled);

        public WafRule? GetRule(string ruleId) => _rules.GetValueOrDefault(ruleId);

        private Dictionary<string, WafRule> InitializeRules()
        {
            return new Dictionary<string, WafRule>
            {
                ["WAF-001"] = new WafRule
                {
                    Id = "WAF-001",
                    Name = "SQL Injection Detection",
                    Type = WafViolationType.SqlInjection,
                    Severity = WafSeverity.Critical,
                    Patterns = new List<string>
                    {
                        @"\b(union|select|insert|update|delete|drop|exec|execute)\b",
                        @"\b(or|and)\b\s*\d+=\d+",
                        @"(--|#|\/\*)",
                        @"\bexec\s*\(",
                        @"\bsp_executesql\b"
                    },
                    TargetFields = new List<string> { "QueryString", "Body", "Headers" },
                    Action = "Block",
                    IsEnabled = true
                },
                ["WAF-002"] = new WafRule
                {
                    Id = "WAF-002",
                    Name = "XSS Basic Detection",
                    Type = WafViolationType.Xss,
                    Severity = WafSeverity.High,
                    Patterns = new List<string>
                    {
                        @"<script",
                        @"javascript:",
                        @"onerror=",
                        @"onload=",
                        @"onclick=",
                        @"alert\(",
                        @"document\.cookie",
                        @"<iframe"
                    },
                    TargetFields = new List<string> { "Body", "Headers" },
                    Action = "Block",
                    IsEnabled = true
                },
                ["WAF-003"] = new WafRule
                {
                    Id = "WAF-003",
                    Name = "Path Traversal Detection",
                    Type = WafViolationType.PathTraversal,
                    Severity = WafSeverity.High,
                    Patterns = new List<string>
                    {
                        @"\.\.\/",
                        @"\.\.\\",
                        @"%2e%2e",
                        @"\/etc\/passwd",
                        @"\/windows\/system32"
                    },
                    TargetFields = new List<string> { "Url", "QueryString" },
                    Action = "Block",
                    IsEnabled = true
                },
                ["WAF-004"] = new WafRule
                {
                    Id = "WAF-004",
                    Name = "Command Injection Detection",
                    Type = WafViolationType.CommandInjection,
                    Severity = WafSeverity.Critical,
                    Patterns = new List<string>
                    {
                        @"\|nc\s",
                        @";wget\s",
                        @";curl\s",
                        @"\$\(",
                        @"\$\{",
                        @"cmd\.exe",
                        @"\/bin\/bash"
                    },
                    TargetFields = new List<string> { "QueryString", "Body" },
                    Action = "Block",
                    IsEnabled = true
                },
                ["WAF-005"] = new WafRule
                {
                    Id = "WAF-005",
                    Name = "Template Injection Detection",
                    Type = WafViolationType.TemplateInjection,
                    Severity = WafSeverity.High,
                    Patterns = new List<string>
                    {
                        @"\{\{",
                        @"\}\}",
                        @"\{%",
                        @"%\}",
                        @"<%",
                        @"#\{"
                    },
                    TargetFields = new List<string> { "Body", "QueryString" },
                    Action = "Block",
                    IsEnabled = true
                },
                ["WAF-006"] = new WafRule
                {
                    Id = "WAF-006",
                    Name = "LDAP Injection Detection",
                    Type = WafViolationType.LdapInjection,
                    Severity = WafSeverity.Medium,
                    Patterns = new List<string>
                    {
                        @"\*\(cn=\*",
                        @"\*\(uid=\*",
                        @"\)&\(",
                        @"\)\|\("
                    },
                    TargetFields = new List<string> { "QueryString", "Body" },
                    Action = "Log",
                    IsEnabled = true
                },
                ["WAF-007"] = new WafRule
                {
                    Id = "WAF-007",
                    Name = "XML Injection Detection",
                    Type = WafViolationType.XmlInjection,
                    Severity = WafSeverity.Medium,
                    Patterns = new List<string>
                    {
                        @"<!ENTITY",
                        @"<!DOCTYPE",
                        @"&xxe;",
                        @"cdata\("
                    },
                    TargetFields = new List<string> { "Body", "Headers" },
                    Action = "Log",
                    IsEnabled = true
                },
                ["WAF-008"] = new WafRule
                {
                    Id = "WAF-008",
                    Name = "Suspicious User Agent",
                    Type = WafViolationType.SuspiciousUserAgent,
                    Severity = WafSeverity.Low,
                    Patterns = new List<string>
                    {
                        @"sqlmap",
                        @"nmap",
                        @"nikto",
                        @"dirb",
                        @"gobuster",
                        @"ffuf",
                        @"wfuzz",
                        @"burp",
                        @"owasp",
                        @"pentest"
                    },
                    TargetFields = new List<string> { "Headers" },
                    Action = "Log",
                    IsEnabled = true
                }
            };
        }
    }
}
