using System.Net;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using VCloud.TenantDbProvisioner.Core;

var app = TenantDatabaseProvisionerWebApplicationFactory
    .Build(TenantDatabaseProvisionerWebApplicationFactory.CreateBuilder(args));
app.Run();

public static class TenantDatabaseProvisionerWebApplicationFactory
{
    public static WebApplicationBuilder CreateBuilder(string[]? args = null)
    {
        var builder = args == null
            ? WebApplication.CreateBuilder()
            : WebApplication.CreateBuilder(args);

        builder.Services.Configure<TenantDatabaseProvisioningOptions>(
            builder.Configuration.GetSection("TenantDatabaseProvisioning"));

        builder.Services.AddRateLimiter(_ => { });
        builder.Services.AddSingleton<TenantDatabaseProvisioner>();

        return builder;
    }

    public static WebApplication Build(WebApplicationBuilder builder)
    {
        var app = builder.Build();

        var apiKeyHeader = "X-Provisioner-Key";
        var allowedApiKey = Environment.GetEnvironmentVariable("VCLOUD_DB_PROVISIONER_API_KEY");

        app.UseRateLimiter(new RateLimiterOptions
        {
            GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, IPAddress>(context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: context.Connection.RemoteIpAddress!,
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 100,
                        Window = TimeSpan.FromMinutes(1),
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        QueueLimit = 0
                    }))
        });

        app.Use(async (context, next) =>
        {
            var config = context.RequestServices
                .GetRequiredService<IOptions<TenantDatabaseProvisioningOptions>>().Value;

            if (!config.AllowedCallerIps.Contains("*") &&
                !config.AllowedCallerIps.Contains(context.Connection.RemoteIpAddress?.ToString()))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                await context.Response.WriteAsJsonAsync(new { error = "provisioner access denied" });
                return;
            }

            if (!context.Request.Headers.TryGetValue(apiKeyHeader, out var providedKey) ||
                providedKey != allowedApiKey)
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                await context.Response.WriteAsJsonAsync(new { error = "provisioner access denied" });
                return;
            }

            await next();
        });

        var provisioner = app.Services.GetRequiredService<TenantDatabaseProvisioner>();

        app.MapGet("/v1/databases/health", async () =>
        {
            var isHealthy = await provisioner.CheckHealthAsync();
            return isHealthy
                ? Results.Ok(new { status = "healthy", timestamp = DateTime.UtcNow })
                : Results.BadRequest(new { status = "unhealthy" });
        });

        app.MapPost("/v1/databases", async (CreateTenantDatabaseRequest request) =>
        {
            if (string.IsNullOrWhiteSpace(request.TenantId))
                return Results.BadRequest(new { error = "TenantId is required" });

            var normalizedTenantId = provisioner.NormalizeTenantId(request.TenantId);

            try
            {
                var response = await provisioner.CreateDatabaseAsync(request);
                return Results.Created($"/v1/databases/tenants/{normalizedTenantId}", response);
            }
            catch (TenantDatabaseAlreadyExistsException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        });

        app.MapPost("/v1/databases/tenants", async (CreateTenantDatabaseRequest request) =>
        {
            if (string.IsNullOrWhiteSpace(request.TenantId))
                return Results.BadRequest(new { error = "TenantId is required" });

            var normalizedTenantId = provisioner.NormalizeTenantId(request.TenantId);
            var summary = await provisioner.CreateTenantDatabaseAsync(request);

            return Results.Created($"/v1/databases/tenants/{normalizedTenantId}", summary);
        });

        app.MapGet("/v1/databases/tenants/{tenantId}", async (string tenantId) =>
        {
            var normalizedTenantId = provisioner.NormalizeTenantId(tenantId);
            var summary = await provisioner.GetTenantDatabaseSummaryAsync(normalizedTenantId);

            if (summary == null)
                return Results.NotFound(new { error = $"Tenant '{tenantId}' not found" });

            return Results.Ok(summary);
        });

        return app;
    }
}
