using System.Net;
using FastApi_NetCore.Features.Tenants.Models;

namespace FastApi_NetCore.Features.Tenants.Contracts
{
    public interface ITenantResolver
    {
        TenantResolutionResult Resolve(HttpListenerContext context);
        IReadOnlyList<ITenantStrategy> Strategies { get; }
        void AddStrategy(ITenantStrategy strategy);
    }

    public class TenantResolutionResult
    {
        public bool Success { get; set; }
        public string? TenantId { get; set; }
        public Tenant? Tenant { get; set; }
        public string? ErrorMessage { get; set; }
        public TenantResolutionStatus Status { get; set; }

        public static TenantResolutionResult Failed(string errorMessage) => new()
        {
            Success = false,
            Status = TenantResolutionStatus.Failed,
            ErrorMessage = errorMessage
        };

        public static TenantResolutionResult NotFound(string errorMessage) => new()
        {
            Success = false,
            Status = TenantResolutionStatus.TenantNotFound,
            ErrorMessage = errorMessage
        };

        public static TenantResolutionResult Resolved(string tenantId, Tenant tenant) => new()
        {
            Success = true,
            Status = TenantResolutionStatus.Resolved,
            TenantId = tenantId,
            Tenant = tenant
        };

        public static TenantResolutionResult NotEnabled() => new()
        {
            Success = true,
            Status = TenantResolutionStatus.MultiTenantDisabled
        };
    }

    public enum TenantResolutionStatus
    {
        MultiTenantDisabled,
        Resolved,
        TenantNotFound,
        Failed,
        NotFound
    }
}