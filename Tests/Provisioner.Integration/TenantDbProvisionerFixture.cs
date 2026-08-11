using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Xunit;

namespace FastApi_NetCore.Tests.Provisioner.Integration;

public sealed class TenantDbProvisionerFixture : IDisposable, IAsyncLifetime
{
    private readonly HttpClient _client;
    private readonly string _apiKey;
    private readonly HashSet<string> _createdDatabases = new();
    private readonly HashSet<string> _createdLogins = new();
    private readonly string _baseUrl;
    private readonly CancellationTokenSource _cts;

    public HttpClient Client => _client;
    public string ApiKey => _apiKey;
    public IReadOnlyCollection<string> CreatedDatabases => _createdDatabases;
    public IReadOnlyCollection<string> CreatedLogins => _createdLogins;

    public TenantDbProvisionerFixture()
    {
        _apiKey = "test-api-key-001";
        var port = GetFreePort();
        _baseUrl = $"http://127.0.0.1:{port}";
        _cts = new CancellationTokenSource();

        Environment.SetEnvironmentVariable("VCLOUD_DB_PROVISIONER_API_KEY", _apiKey);
        Environment.SetEnvironmentVariable("VCLOUD_DB_PROVISIONER_CONNECTION_STRING",
            "Server=localhost;Database=master;User Id=vct_test_provisioner;Password=Vct!TestProvisioner2026;TrustServerCertificate=True;");
        Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Production");
        Environment.SetEnvironmentVariable("ASPNETCORE_URLS", _baseUrl);

        var builder = TenantDatabaseProvisionerWebApplicationFactory.CreateBuilder();
        var app = TenantDatabaseProvisionerWebApplicationFactory.Build(builder);

        _ = Task.Run(async () =>
        {
            try { await app.RunAsync(); }
            catch { }
        });

        Thread.Sleep(2500);

        _client = new HttpClient { BaseAddress = new Uri(_baseUrl), Timeout = TimeSpan.FromSeconds(30) };
    }

    public void RegisterDatabase(string dbName) => _createdDatabases.Add(dbName);
    public void RegisterLogin(string loginName) => _createdLogins.Add(loginName);

    public async Task<HttpResponseMessage> GetAsync(string url, bool withKey = true)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (withKey) request.Headers.Add("X-Provisioner-Key", _apiKey);
        return await _client.SendAsync(request);
    }

    public async Task<HttpResponseMessage> PostAsync(string url, object body, bool withKey = true)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url);
        request.Content = JsonContent.Create(body);
        if (withKey) request.Headers.Add("X-Provisioner-Key", _apiKey);
        return await _client.SendAsync(request);
    }

    public async Task CleanupTestArtifactsAsync()
    {
        var masterConnStr =
            "Server=localhost;Database=master;User Id=vct_test_provisioner;Password=Vct!TestProvisioner2026;TrustServerCertificate=True;";

        foreach (var db in _createdDatabases.ToList())
        {
            try
            {
                await using var conn = new SqlConnection(masterConnStr);
                await conn.OpenAsync();
                await using var cmd = new SqlCommand($"DROP DATABASE IF EXISTS [{db}]", conn);
                await cmd.ExecuteNonQueryAsync();
            }
            catch { }
        }
        _createdDatabases.Clear();

        foreach (var login in _createdLogins.ToList())
        {
            try
            {
                await using var conn = new SqlConnection(masterConnStr);
                await conn.OpenAsync();
                await using var cmd = new SqlCommand($"DROP LOGIN IF EXISTS [{login}]", conn);
                await cmd.ExecuteNonQueryAsync();
            }
            catch { }
        }
        _createdLogins.Clear();

        try
        {
            await using var conn = new SqlConnection(masterConnStr);
            await conn.OpenAsync();
            await using var cmd = new SqlCommand(
                "DELETE FROM [vcloud_gateway].[dbo].[TenantDatabases] WHERE TenantId LIKE 'test_%'", conn);
            await cmd.ExecuteNonQueryAsync();
        }
        catch { }
    }

    public async Task InitializeAsync()
    {
        await RunSetupSqlAsync();
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await CleanupTestArtifactsAsync();
        _cts.Cancel();
        _client.Dispose();
    }

    void IDisposable.Dispose()
    {
        _cts.Cancel();
        _client.Dispose();
    }

    private async Task RunSetupSqlAsync()
    {
        var setupSql = File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "setup.sql"));

        var connStr =
            "Server=localhost;Database=master;Trusted_Connection=True;TrustServerCertificate=True;";

        using var conn = new SqlConnection(connStr);
        conn.Open();

        foreach (var batch in setupSql.Split("GO\n", StringSplitOptions.RemoveEmptyEntries))
        {
            var trimmed = batch.Trim();
            if (string.IsNullOrWhiteSpace(trimmed)) continue;
            try
            {
                using var cmd = new SqlCommand(trimmed, conn);
                cmd.CommandTimeout = 30;
                cmd.ExecuteNonQuery();
            }
            catch (Exception ex)
            {
                var firstLine = trimmed.Split('\n')[0];
                Console.WriteLine($"[WARN] SQL batch '{firstLine}' :: {ex.Message}");
            }
        }
    }

    private static int GetFreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }
}
