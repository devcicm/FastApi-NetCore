using System.Net;
using FastApi_NetCore.Core.Interfaces;
using FastApi_NetCore.Features.Middleware;
using FastApi_NetCore.Features.Tenants.Contracts;

namespace FastApi_NetCore.Features.Tenants.Middleware
{
    public class TenantMiddleware : MiddlewareBase
    {
        private readonly ITenantResolver _tenantResolver;
        private readonly ITenantContext _tenantContext;
        private readonly ILoggerService _logger;

        public TenantMiddleware(
            ITenantResolver tenantResolver,
            ITenantContext tenantContext,
            ILoggerService logger)
        {
            _tenantResolver = tenantResolver;
            _tenantContext = tenantContext;
            _logger = logger;
        }

        public override async Task InvokeAsync(HttpListenerContext context, Func<Task> next, CancellationToken cancellationToken)
        {
            var result = _tenantResolver.Resolve(context);

            switch (result.Status)
            {
                case Contracts.TenantResolutionStatus.MultiTenantDisabled:
                    await ExecuteNextAsync(next, cancellationToken);
                    return;

                case Contracts.TenantResolutionStatus.Resolved:
                    _tenantContext.SetTenant(result.Tenant!);
                    context.Response.Headers["X-Tenant-Id"] = result.TenantId;
                    _logger.LogDebug($"[TENANT] Request resolved to tenant: {result.TenantId}");
                    break;

                case Contracts.TenantResolutionStatus.TenantNotFound:
                    _logger.LogWarning($"[TENANT] Tenant not found: {result.ErrorMessage}");
                    context.Response.StatusCode = 404;
                    context.Response.ContentType = "application/json";
                    await context.Response.OutputStream.WriteAsync(
                        System.Text.Encoding.UTF8.GetBytes("{\"error\":\"Tenant not found\"}"));
                    return;

                case Contracts.TenantResolutionStatus.Failed:
                    _logger.LogError($"[TENANT] Tenant resolution failed: {result.ErrorMessage}");
                    context.Response.StatusCode = 400;
                    context.Response.ContentType = "application/json";
                    await context.Response.OutputStream.WriteAsync(
                        System.Text.Encoding.UTF8.GetBytes($"{{\"error\":\"{result.ErrorMessage}\"}}"));
                    return;
            }

            try
            {
                await ExecuteNextAsync(next, cancellationToken);
            }
            finally
            {
                _tenantContext.Clear();
            }
        }
    }
}