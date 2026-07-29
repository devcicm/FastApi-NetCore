using FastApi_NetCore.Core.Security.WAF.Models;

using FastApi_NetCore.Core.Security.WAF.Models;

namespace FastApi_NetCore.Core.Security.WAF.Contracts
{
    public interface IWafManager
    {
        void ReportViolation(WafViolation violation);
        WafStatistics GetStatistics();
        void ResetStatistics();
        IReadOnlyList<WafViolation> GetRecentViolations(int count = 100);
        bool IsEnabled { get; }
        void IncrementRequestCount();
    }

    public interface IWafRuleProvider
    {
        IEnumerable<WafRule> GetRules();
        WafRule? GetRule(string ruleId);
    }
}
