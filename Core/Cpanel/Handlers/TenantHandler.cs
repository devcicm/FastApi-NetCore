using FastApi_NetCore.Core.Interfaces;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace FastApi_NetCore.Core.Cpanel.Handlers
{
    public class TenantHandler
    {
        private readonly ILoggerService _logger;
        private readonly string _dataPath;
        private List<Tenant> _tenants;

        public TenantHandler(ILoggerService logger, string dataPath)
        {
            _logger = logger;
            _dataPath = dataPath;
            _tenants = new List<Tenant>();
            LoadTenants();
        }

        private void LoadTenants()
        {
            var filePath = Path.Combine(_dataPath, "tenants.json");
            if (File.Exists(filePath))
            {
                try
                {
                    var json = File.ReadAllText(filePath);
                    _tenants = JsonSerializer.Deserialize<List<Tenant>>(json, new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    }) ?? new List<Tenant>();
                }
                catch (Exception ex)
                {
                    _logger.LogError($"[CPANEL-TENANT] Error loading tenants: {ex.Message}");
                    _tenants = new List<Tenant>();
                }
            }
        }

        private void SaveTenants()
        {
            var filePath = Path.Combine(_dataPath, "tenants.json");
            var json = JsonSerializer.Serialize(_tenants, new JsonSerializerOptions
            {
                WriteIndented = true,
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            });
            File.WriteAllText(filePath, json);
        }

        public async Task HandleListAsync(HttpListenerContext context)
        {
            if (context.Request.HttpMethod != "GET")
            {
                await WriteJsonResponse(context.Response, 405, new { error = "Method Not Allowed" });
                return;
            }

            await WriteJsonResponse(context.Response, 200, new { tenants = _tenants });
        }

        public async Task HandleGetAsync(HttpListenerContext context, string id)
        {
            if (context.Request.HttpMethod != "GET")
            {
                await WriteJsonResponse(context.Response, 405, new { error = "Method Not Allowed" });
                return;
            }

            var tenant = _tenants.FirstOrDefault(t => t.Id == id);
            if (tenant == null)
            {
                await WriteJsonResponse(context.Response, 404, new { error = "Tenant not found" });
                return;
            }

            await WriteJsonResponse(context.Response, 200, tenant);
        }

        public async Task HandleCreateAsync(HttpListenerContext context)
        {
            if (context.Request.HttpMethod != "POST")
            {
                await WriteJsonResponse(context.Response, 405, new { error = "Method Not Allowed" });
                return;
            }

            try
            {
                using var reader = new StreamReader(context.Request.InputStream);
                var body = await reader.ReadToEndAsync();
                var request = JsonSerializer.Deserialize<CreateTenantRequest>(body, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

                if (request == null)
                {
                    await WriteJsonResponse(context.Response, 400, new { error = "Invalid request body" });
                    return;
                }

                var tenant = new Tenant
                {
                    Id = Guid.NewGuid().ToString("N")[..12],
                    Name = request.Name ?? "",
                    Email = request.Email ?? "",
                    PlanType = request.PlanType ?? "Personal",
                    Status = "Active",
                    RateLimit = request.RateLimit ?? 1000,
                    MaxApiKeys = request.MaxApiKeys ?? 10,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };

                _tenants.Add(tenant);
                SaveTenants();

                _logger.LogInformation($"[CPANEL-TENANT] Created tenant: {tenant.Id} - {tenant.Name}");

                await WriteJsonResponse(context.Response, 201, tenant);
            }
            catch (Exception ex)
            {
                _logger.LogError($"[CPANEL-TENANT] Create error: {ex.Message}");
                await WriteJsonResponse(context.Response, 500, new { error = "Internal server error" });
            }
        }

        public async Task HandleUpdateAsync(HttpListenerContext context, string id)
        {
            if (context.Request.HttpMethod != "PUT")
            {
                await WriteJsonResponse(context.Response, 405, new { error = "Method Not Allowed" });
                return;
            }

            try
            {
                var tenant = _tenants.FirstOrDefault(t => t.Id == id);
                if (tenant == null)
                {
                    await WriteJsonResponse(context.Response, 404, new { error = "Tenant not found" });
                    return;
                }

                using var reader = new StreamReader(context.Request.InputStream);
                var body = await reader.ReadToEndAsync();
                var request = JsonSerializer.Deserialize<UpdateTenantRequest>(body, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

                if (request == null)
                {
                    await WriteJsonResponse(context.Response, 400, new { error = "Invalid request body" });
                    return;
                }

                if (!string.IsNullOrEmpty(request.Name))
                    tenant.Name = request.Name;
                if (!string.IsNullOrEmpty(request.Email))
                    tenant.Email = request.Email;
                if (request.RateLimit.HasValue)
                    tenant.RateLimit = request.RateLimit.Value;
                if (request.MaxApiKeys.HasValue)
                    tenant.MaxApiKeys = request.MaxApiKeys.Value;
                if (!string.IsNullOrEmpty(request.Status))
                    tenant.Status = request.Status;

                tenant.UpdatedAt = DateTime.UtcNow;

                SaveTenants();
                _logger.LogInformation($"[CPANEL-TENANT] Updated tenant: {id}");

                await WriteJsonResponse(context.Response, 200, tenant);
            }
            catch (Exception ex)
            {
                _logger.LogError($"[CPANEL-TENANT] Update error: {ex.Message}");
                await WriteJsonResponse(context.Response, 500, new { error = "Internal server error" });
            }
        }

        public async Task HandleDeleteAsync(HttpListenerContext context, string id)
        {
            if (context.Request.HttpMethod != "DELETE")
            {
                await WriteJsonResponse(context.Response, 405, new { error = "Method Not Allowed" });
                return;
            }

            try
            {
                var tenant = _tenants.FirstOrDefault(t => t.Id == id);
                if (tenant == null)
                {
                    await WriteJsonResponse(context.Response, 404, new { error = "Tenant not found" });
                    return;
                }

                tenant.Status = "Deleted";
                tenant.UpdatedAt = DateTime.UtcNow;
                SaveTenants();

                _logger.LogInformation($"[CPANEL-TENANT] Deleted tenant: {id}");

                await WriteJsonResponse(context.Response, 200, new { success = true });
            }
            catch (Exception ex)
            {
                _logger.LogError($"[CPANEL-TENANT] Delete error: {ex.Message}");
                await WriteJsonResponse(context.Response, 500, new { error = "Internal server error" });
            }
        }

        public async Task HandleSuspendAsync(HttpListenerContext context, string id)
        {
            if (context.Request.HttpMethod != "POST")
            {
                await WriteJsonResponse(context.Response, 405, new { error = "Method Not Allowed" });
                return;
            }

            var tenant = _tenants.FirstOrDefault(t => t.Id == id);
            if (tenant == null)
            {
                await WriteJsonResponse(context.Response, 404, new { error = "Tenant not found" });
                return;
            }

            tenant.Status = "Suspended";
            tenant.UpdatedAt = DateTime.UtcNow;
            SaveTenants();

            await WriteJsonResponse(context.Response, 200, tenant);
        }

        public async Task HandleActivateAsync(HttpListenerContext context, string id)
        {
            if (context.Request.HttpMethod != "POST")
            {
                await WriteJsonResponse(context.Response, 405, new { error = "Method Not Allowed" });
                return;
            }

            var tenant = _tenants.FirstOrDefault(t => t.Id == id);
            if (tenant == null)
            {
                await WriteJsonResponse(context.Response, 404, new { error = "Tenant not found" });
                return;
            }

            tenant.Status = "Active";
            tenant.UpdatedAt = DateTime.UtcNow;
            SaveTenants();

            await WriteJsonResponse(context.Response, 200, tenant);
        }

        public static async Task WriteJsonResponse(HttpListenerResponse response, int statusCode, object? data)
        {
            response.StatusCode = statusCode;
            response.ContentType = "application/json; charset=utf-8";
            response.Headers["Cache-Control"] = "no-cache";

            if (data != null)
            {
                var json = JsonSerializer.Serialize(data, new JsonSerializerOptions
                {
                    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                    DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
                });
                var bytes = Encoding.UTF8.GetBytes(json);
                response.ContentLength64 = bytes.Length;
                await response.OutputStream.WriteAsync(bytes);
            }
            else
            {
                response.ContentLength64 = 0;
            }
        }
    }

    public class Tenant
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string PlanType { get; set; } = "Personal";
        public string Status { get; set; } = "Active";
        public int RateLimit { get; set; } = 1000;
        public int MaxApiKeys { get; set; } = 10;
        public int ActiveApiKeys { get; set; } = 0;
        public long TotalRequests { get; set; } = 0;
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public DateTime? LastActivityAt { get; set; }
    }

    public class CreateTenantRequest
    {
        public string? Name { get; set; }
        public string? Email { get; set; }
        public string? PlanType { get; set; }
        public int? RateLimit { get; set; }
        public int? MaxApiKeys { get; set; }
    }

    public class UpdateTenantRequest
    {
        public string? Name { get; set; }
        public string? Email { get; set; }
        public string? Status { get; set; }
        public int? RateLimit { get; set; }
        public int? MaxApiKeys { get; set; }
    }
}
