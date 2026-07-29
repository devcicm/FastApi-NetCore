using System.Collections.Concurrent;
using System.Net;
using FastApi_NetCore.Core.Interfaces;
using FastApi_NetCore.Core.Security.WAF.Contracts;
using FastApi_NetCore.Core.Security.WAF.Models;
using FastApi_NetCore.Features.Middleware;

namespace FastApi_NetCore.Core.Security.WAF.Middleware
{
    public class WafReportingMiddleware : MiddlewareBase
    {
        private readonly IWafManager _wafManager;
        private readonly IWafRuleProvider _ruleProvider;
        private readonly ILoggerService _logger;

        private static readonly ConcurrentDictionary<string, List<WafViolation>> _requestViolations = new();

        public WafReportingMiddleware(
            IWafManager wafManager,
            IWafRuleProvider ruleProvider,
            ILoggerService logger)
        {
            _wafManager = wafManager;
            _ruleProvider = ruleProvider;
            _logger = logger;
        }

        public override async Task InvokeAsync(HttpListenerContext context, Func<Task> next, CancellationToken cancellationToken)
        {
            var requestId = Guid.NewGuid().ToString("N")[..12];
            var clientIp = GetClientIp(context.Request);

            _wafManager.IncrementRequestCount();

            try
            {
                await ExecuteNextAsync(next, cancellationToken);
            }
            finally
            {
                if (_requestViolations.TryRemove(requestId, out var violations) && violations.Count > 0)
                {
                    foreach (var violation in violations)
                    {
                        violation.RequestId = requestId;
                        _wafManager.ReportViolation(violation);
                    }
                }
            }
        }

        public static void RecordViolation(
            string ruleId,
            string ruleName,
            WafViolationType type,
            WafSeverity severity,
            string message,
            string? matchedValue,
            string targetField,
            string clientIp,
            string requestPath,
            string? correlationId,
            string action)
        {
            var violation = new WafViolation
            {
                RuleId = ruleId,
                RuleName = ruleName,
                Type = type,
                Severity = severity,
                Message = message,
                MatchedValue = matchedValue,
                TargetField = targetField,
                ClientIp = clientIp,
                RequestPath = requestPath,
                CorrelationId = correlationId,
                Action = action,
                Timestamp = DateTimeOffset.UtcNow
            };

            var requestId = GetCurrentRequestId();
            if (!string.IsNullOrEmpty(requestId))
            {
                _requestViolations.AddOrUpdate(
                    requestId,
                    new List<WafViolation> { violation },
                    (_, list) => { list.Add(violation); return list; });
            }
        }

        private static string GetCurrentRequestId()
        {
            return System.Threading.Thread.CurrentThread.ManagedThreadId.ToString();
        }

        public static List<WafViolation> CheckRequest(
            HttpListenerRequest request,
            IWafRuleProvider ruleProvider,
            string clientIp,
            string? correlationId)
        {
            var violations = new List<WafViolation>();

            foreach (var rule in ruleProvider.GetRules())
            {
                foreach (var targetField in rule.TargetFields)
                {
                    var valueToCheck = GetTargetValue(request, targetField);
                    if (string.IsNullOrEmpty(valueToCheck)) continue;

                    foreach (var pattern in rule.Patterns)
                    {
                        try
                        {
                            var match = System.Text.RegularExpressions.Regex.Match(
                                valueToCheck,
                                pattern,
                                System.Text.RegularExpressions.RegexOptions.IgnoreCase);

                            if (match.Success)
                            {
                                violations.Add(new WafViolation
                                {
                                    RuleId = rule.Id,
                                    RuleName = rule.Name,
                                    Type = rule.Type,
                                    Severity = rule.Severity,
                                    Message = $"Pattern '{pattern}' matched",
                                    MatchedValue = match.Value.Length > 100
                                        ? match.Value[..100] + "..."
                                        : match.Value,
                                    TargetField = targetField,
                                    ClientIp = clientIp,
                                    RequestPath = request.Url?.AbsolutePath ?? "/",
                                    CorrelationId = correlationId,
                                    Action = rule.Action,
                                    Timestamp = DateTimeOffset.UtcNow
                                });
                                break;
                            }
                        }
                        catch (System.Text.RegularExpressions.RegexMatchTimeoutException)
                        {
                        }
                    }
                }
            }

            return violations;
        }

        private static string? GetTargetValue(HttpListenerRequest request, string targetField)
        {
            return targetField switch
            {
                "Url" => request.Url?.AbsolutePath,
                "QueryString" => request.Url?.Query,
                "Body" => null,
                "Headers" => request.Headers["User-Agent"],
                "UserAgent" => request.Headers["User-Agent"],
                "ContentType" => request.ContentType,
                "Referer" => request.Headers["Referer"],
                _ => null
            };
        }

        private static string GetClientIp(HttpListenerRequest request)
        {
            var forwardedFor = request.Headers["X-Forwarded-For"];
            if (!string.IsNullOrEmpty(forwardedFor))
            {
                return forwardedFor.Split(',')[0].Trim();
            }

            var realIp = request.Headers["X-Real-IP"];
            if (!string.IsNullOrEmpty(realIp))
            {
                return realIp.Trim();
            }

            return request.RemoteEndPoint?.Address?.ToString() ?? "Unknown";
        }
    }
}
