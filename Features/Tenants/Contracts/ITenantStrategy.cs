using System.Net;

namespace FastApi_NetCore.Features.Tenants.Contracts
{
    public interface ITenantStrategy
    {
        string Name { get; }
        int Priority { get; }
        bool IsEnabled { get; }
        Task<TenantStrategyResult> ResolveAsync(HttpListenerContext context);
    }

    public class TenantStrategyResult
    {
        public bool Success { get; set; }
        public string? TenantId { get; set; }
        public string? ErrorMessage { get; set; }

        public static TenantStrategyResult Failed(string errorMessage) => new()
        {
            Success = false,
            ErrorMessage = errorMessage
        };

        public static TenantStrategyResult NotApplicable() => new()
        {
            Success = false,
            ErrorMessage = "Strategy not applicable for this request"
        };

        public static TenantStrategyResult Found(string tenantId) => new()
        {
            Success = true,
            TenantId = tenantId
        };
    }
}