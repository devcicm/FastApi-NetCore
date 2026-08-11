using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using VCloud.TenantDbProvisioner.Core;

var app = TenantDatabaseProvisionerWebApplicationFactory.Build(
    TenantDatabaseProvisionerWebApplicationFactory.CreateBuilder(args));
app.Run();

public static class TenantDatabaseProvisionerWebApplicationFactory
{
    public static WebApplicationBuilder CreateBuilder(string[]? args = null)
    {
        var builder = args is null ? WebApplication.CreateBuilder() : WebApplication.CreateBuilder(args);
        builder.Services.Configure<TenantDatabaseProvisioningOptions>(
            builder.Configuration.GetSection("TenantDatabaseProvisioning"));
        builder.Services.AddSingleton<TenantDatabaseProvisioner>();
        builder.Services.AddRateLimiter(options => options.AddFixedWindowLimiter("provision", limiter =>
        {
            limiter.PermitLimit = 10;
            limiter.Window = TimeSpan.FromMinutes(1);
            limiter.QueueLimit = 0;
        }));
        return builder;
    }

    public static WebApplication Build(WebApplicationBuilder builder)
    {
        var app = builder.Build();
        app.UseRateLimiter();
        app.Use(async (context, next) =>
        {
            var options = context.RequestServices.GetRequiredService<IOptions<TenantDatabaseProvisioningOptions>>().Value;
            var expected = Environment.GetEnvironmentVariable("VCLOUD_DB_PROVISIONER_API_KEY");
            var remoteIp = context.Connection.RemoteIpAddress?.ToString();
            var provided = context.Request.Headers["X-Provisioner-Key"].ToString();
            if (!options.Enabled || string.IsNullOrWhiteSpace(expected) || !IsAllowedCaller(remoteIp, options.AllowedCallerIps) || !ConstantTimeEquals(provided, expected))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                await context.Response.WriteAsJsonAsync(new { error = "provisioner access denied" });
                return;
            }
            await next();
        });
        app.MapGet("/v1/databases/health", async (TenantDatabaseProvisioner provisioner, CancellationToken ct) =>
            await provisioner.CheckHealthAsync(ct) ? Results.Ok(new { status = "healthy", service = "vcloud-tenant-db-provisioner" }) : Results.Problem(statusCode: 503, title: "database unavailable"));
        app.MapPost("/v1/databases", CreateDatabase).RequireRateLimiting("provision");
        app.MapPost("/v1/databases/tenants", CreateDatabase).RequireRateLimiting("provision");
        app.MapGet("/v1/databases/tenants/{tenantId}", async (string tenantId, TenantDatabaseProvisioner provisioner, CancellationToken ct) =>
        {
            try { return Results.Ok(await provisioner.ListAsync(tenantId, ct)); }
            catch (ArgumentException ex) { return Results.BadRequest(new { error = ex.Message }); }
        });
        return app;
    }

    private static async Task<IResult> CreateDatabase(CreateTenantDatabaseRequest request, TenantDatabaseProvisioner provisioner, CancellationToken ct)
    {
        try
        {
            var response = await provisioner.CreateAsync(request.TenantId, request.ResourceKey, request.DatabaseRole, ct);
            return Results.Created($"/v1/databases/tenants/{response.TenantId}/{response.ResourceKey}", response);
        }
        catch (TenantDatabaseAlreadyExistsException ex)
        {
            return Results.Conflict(new { error = "tenant database resource already exists", tenantId = ex.TenantId, resourceKey = ex.ResourceKey, databaseName = ex.DatabaseName });
        }
        catch (ArgumentException ex) { return Results.BadRequest(new { error = ex.Message }); }
        catch (InvalidOperationException) { return Results.Problem(statusCode: 503, title: "database provisioner unavailable"); }
    }

    private static bool IsAllowedCaller(string? remoteIp, IReadOnlyCollection<string> allowedIps) =>
        !string.IsNullOrWhiteSpace(remoteIp) && allowedIps.Contains(remoteIp, StringComparer.OrdinalIgnoreCase);

    private static bool ConstantTimeEquals(string provided, string expected)
    {
        if (string.IsNullOrWhiteSpace(provided)) return false;
        var left = Encoding.UTF8.GetBytes(provided);
        var right = Encoding.UTF8.GetBytes(expected);
        return left.Length == right.Length && CryptographicOperations.FixedTimeEquals(left, right);
    }
}