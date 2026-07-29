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
    public class ContractHandler
    {
        private readonly ILoggerService _logger;
        private readonly string _dataPath;
        private List<Contract> _contracts;

        public ContractHandler(ILoggerService logger, string dataPath)
        {
            _logger = logger;
            _dataPath = dataPath;
            _contracts = new List<Contract>();
            LoadContracts();
        }

        private void LoadContracts()
        {
            var filePath = Path.Combine(_dataPath, "contracts.json");
            if (File.Exists(filePath))
            {
                try
                {
                    var json = File.ReadAllText(filePath);
                    _contracts = JsonSerializer.Deserialize<List<Contract>>(json, new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    }) ?? new List<Contract>();
                }
                catch (Exception ex)
                {
                    _logger.LogError($"[CPANEL-CONTRACT] Error loading contracts: {ex.Message}");
                    _contracts = new List<Contract>();
                }
            }
        }

        private void SaveContracts()
        {
            var filePath = Path.Combine(_dataPath, "contracts.json");
            var json = JsonSerializer.Serialize(_contracts, new JsonSerializerOptions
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

            var status = context.Request.QueryString["status"];
            var type = context.Request.QueryString["type"];
            var tenantId = context.Request.QueryString["tenantId"];

            var query = _contracts.AsEnumerable();

            if (!string.IsNullOrEmpty(status))
                query = query.Where(c => c.Status == status);
            if (!string.IsNullOrEmpty(type))
                query = query.Where(c => c.ContractType == type);
            if (!string.IsNullOrEmpty(tenantId))
                query = query.Where(c => c.TenantId == tenantId);

            await WriteJsonResponse(context.Response, 200, query.ToList());
        }

        public async Task HandleGetAsync(HttpListenerContext context, string id)
        {
            if (context.Request.HttpMethod != "GET")
            {
                await WriteJsonResponse(context.Response, 405, new { error = "Method Not Allowed" });
                return;
            }

            var contract = _contracts.FirstOrDefault(c => c.Id == id);
            if (contract == null)
            {
                await WriteJsonResponse(context.Response, 404, new { error = "Contract not found" });
                return;
            }

            await WriteJsonResponse(context.Response, 200, contract);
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
                var request = JsonSerializer.Deserialize<CreateContractRequest>(body, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

                if (request == null || string.IsNullOrEmpty(request.TenantId))
                {
                    await WriteJsonResponse(context.Response, 400, new { error = "TenantId is required" });
                    return;
                }

                var contract = new Contract
                {
                    Id = Guid.NewGuid().ToString("N")[..12],
                    TenantId = request.TenantId,
                    ContractType = request.ContractType ?? "Standard",
                    Status = "Active",
                    MaxRequestsPerDay = request.MaxRequestsPerDay ?? 10000,
                    UsedRequestsToday = 0,
                    PricePerRequest = request.PricePerRequest ?? 0.0001m,
                    BillingCycle = request.BillingCycle ?? "Monthly",
                    StartDate = DateTime.UtcNow,
                    EndDate = request.EndDate,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };

                _contracts.Add(contract);
                SaveContracts();

                _logger.LogInformation($"[CPANEL-CONTRACT] Created contract: {contract.Id} for tenant {contract.TenantId}");

                await WriteJsonResponse(context.Response, 201, contract);
            }
            catch (Exception ex)
            {
                _logger.LogError($"[CPANEL-CONTRACT] Create error: {ex.Message}");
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
                var contract = _contracts.FirstOrDefault(c => c.Id == id);
                if (contract == null)
                {
                    await WriteJsonResponse(context.Response, 404, new { error = "Contract not found" });
                    return;
                }

                using var reader = new StreamReader(context.Request.InputStream);
                var body = await reader.ReadToEndAsync();
                var request = JsonSerializer.Deserialize<UpdateContractRequest>(body, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

                if (request == null)
                {
                    await WriteJsonResponse(context.Response, 400, new { error = "Invalid request body" });
                    return;
                }

                if (request.MaxRequestsPerDay.HasValue)
                    contract.MaxRequestsPerDay = request.MaxRequestsPerDay.Value;
                if (request.PricePerRequest.HasValue)
                    contract.PricePerRequest = request.PricePerRequest.Value;
                if (!string.IsNullOrEmpty(request.BillingCycle))
                    contract.BillingCycle = request.BillingCycle;
                if (!string.IsNullOrEmpty(request.Status))
                    contract.Status = request.Status;
                if (request.EndDate.HasValue)
                    contract.EndDate = request.EndDate;

                contract.UpdatedAt = DateTime.UtcNow;
                SaveContracts();

                _logger.LogInformation($"[CPANEL-CONTRACT] Updated contract: {id}");

                await WriteJsonResponse(context.Response, 200, contract);
            }
            catch (Exception ex)
            {
                _logger.LogError($"[CPANEL-CONTRACT] Update error: {ex.Message}");
                await WriteJsonResponse(context.Response, 500, new { error = "Internal server error" });
            }
        }

        public async Task HandleTerminateAsync(HttpListenerContext context, string id)
        {
            if (context.Request.HttpMethod != "POST")
            {
                await WriteJsonResponse(context.Response, 405, new { error = "Method Not Allowed" });
                return;
            }

            var contract = _contracts.FirstOrDefault(c => c.Id == id);
            if (contract == null)
            {
                await WriteJsonResponse(context.Response, 404, new { error = "Contract not found" });
                return;
            }

            contract.Status = "Terminated";
            contract.EndDate = DateTime.UtcNow;
            contract.UpdatedAt = DateTime.UtcNow;
            SaveContracts();

            _logger.LogInformation($"[CPANEL-CONTRACT] Terminated contract: {id}");

            await WriteJsonResponse(context.Response, 200, contract);
        }

        public async Task HandleCancelAsync(HttpListenerContext context, string id)
        {
            if (context.Request.HttpMethod != "POST")
            {
                await WriteJsonResponse(context.Response, 405, new { error = "Method Not Allowed" });
                return;
            }

            var contract = _contracts.FirstOrDefault(c => c.Id == id);
            if (contract == null)
            {
                await WriteJsonResponse(context.Response, 404, new { error = "Contract not found" });
                return;
            }

            contract.Status = "Cancelled";
            contract.EndDate = DateTime.UtcNow;
            contract.UpdatedAt = DateTime.UtcNow;
            SaveContracts();

            _logger.LogInformation($"[CPANEL-CONTRACT] Cancelled contract: {id}");

            await WriteJsonResponse(context.Response, 200, contract);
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

    public class Contract
    {
        public string Id { get; set; } = string.Empty;
        public string TenantId { get; set; } = string.Empty;
        public string ContractType { get; set; } = "Standard";
        public string Status { get; set; } = "Active";
        public int MaxRequestsPerDay { get; set; } = 10000;
        public int UsedRequestsToday { get; set; } = 0;
        public decimal PricePerRequest { get; set; } = 0.0001m;
        public string BillingCycle { get; set; } = "Monthly";
        public DateTime StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public decimal TotalCost { get; set; } = 0;
    }

    public class CreateContractRequest
    {
        public string? TenantId { get; set; }
        public string? ContractType { get; set; }
        public int? MaxRequestsPerDay { get; set; }
        public decimal? PricePerRequest { get; set; }
        public string? BillingCycle { get; set; }
        public DateTime? EndDate { get; set; }
    }

    public class UpdateContractRequest
    {
        public int? MaxRequestsPerDay { get; set; }
        public decimal? PricePerRequest { get; set; }
        public string? BillingCycle { get; set; }
        public string? Status { get; set; }
        public DateTime? EndDate { get; set; }
    }
}
