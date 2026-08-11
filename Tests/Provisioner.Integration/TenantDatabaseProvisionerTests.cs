using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace FastApi_NetCore.Tests.Provisioner.Integration;

public class TenantDatabaseProvisionerTests : IClassFixture<TenantDbProvisionerFixture>, IDisposable
{
    private readonly TenantDbProvisionerFixture _f;
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public TenantDatabaseProvisionerTests(TenantDbProvisionerFixture f)
    {
        _f = f;
    }

    public void Dispose()
    {
        _f.CleanupTestArtifactsAsync().Wait();
    }

    #region Auth tests

    [Fact]
    public async Task Health_NoApiKey_Returns403()
    {
        var res = await _f.GetAsync("/v1/databases/health", withKey: false);
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
        var body = await res.Content.ReadAsStringAsync();
        Assert.Contains("provisioner access denied", body);
    }

    [Fact]
    public async Task Health_WrongApiKey_Returns403()
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/v1/databases/health");
        request.Headers.Add("X-Provisioner-Key", "wrong-key");
        var res = await _f.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
    }

    [Fact]
    public async Task Health_CorrectApiKey_ReturnsHealthy()
    {
        var res = await _f.GetAsync("/v1/databases/health");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var json = await res.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        Assert.Equal("healthy", json.GetProperty("status").GetString());
    }

    #endregion

    #region Validation tests

    [Fact]
    public async Task CreateDatabase_EmptyTenantId_ReturnsBadRequest()
    {
        var res = await _f.PostAsync("/v1/databases", new { tenantId = "" });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task CreateDatabase_MissingTenantId_ReturnsBadRequest()
    {
        var res = await _f.PostAsync("/v1/databases", new { });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    #endregion

    #region Provisioning tests

    [Fact]
    public async Task CreateDatabase_ValidRequest_CreatesDatabaseAndLogin()
    {
        var tenantId = $"test_{Guid.NewGuid():N}";
        var res = await _f.PostAsync("/v1/databases", new { tenantId });
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);

        var json = await res.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        var dbName = json.GetProperty("databaseName").GetString()!;
        var prefix = json.GetProperty("databasePrefix").GetString()!;
        var normalizedTenantId = json.GetProperty("tenantId").GetString()!;

        Assert.StartsWith($"{prefix}_", dbName);
        Assert.Equal("Created", json.GetProperty("status").GetString());

        _f.RegisterDatabase(dbName);
        _f.RegisterLogin($"{prefix}_{normalizedTenantId}_user");

        var masterConnStr =
            "Server=localhost;Database=master;User Id=vct_test_provisioner;Password=Vct!TestProvisioner2026;TrustServerCertificate=True;";
        await using var conn = new Microsoft.Data.SqlClient.SqlConnection(masterConnStr);
        await conn.OpenAsync();
        await using var verifyDb = new Microsoft.Data.SqlClient.SqlCommand(
            "SELECT name FROM sys.databases WHERE name = @dbName", conn);
        verifyDb.Parameters.AddWithValue("@dbName", dbName);
        var dbResult = await verifyDb.ExecuteScalarAsync();
        Assert.NotNull(dbResult);

        await using var verifyLogin = new Microsoft.Data.SqlClient.SqlCommand(
            "SELECT name FROM sys.server_principals WHERE name = @loginName", conn);
        verifyLogin.Parameters.AddWithValue("@loginName", $"{prefix}_{normalizedTenantId}_user");
        var loginResult = await verifyLogin.ExecuteScalarAsync();
        Assert.NotNull(loginResult);
    }

    [Fact]
    public async Task CreateDatabase_DuplicateTenant_Returns400()
    {
        var tenantId = $"test_{Guid.NewGuid():N}";

        var res1 = await _f.PostAsync("/v1/databases", new { tenantId });
        Assert.Equal(HttpStatusCode.Created, res1.StatusCode);
        var json1 = await res1.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        _f.RegisterDatabase(json1.GetProperty("databaseName").GetString()!);

        var res2 = await _f.PostAsync("/v1/databases", new { tenantId });
        Assert.Equal(HttpStatusCode.BadRequest, res2.StatusCode);
    }

    [Fact]
    public async Task GetTenant_ExistingTenant_ReturnsSummary()
    {
        var tenantId = $"test_{Guid.NewGuid():N}";

        var createRes = await _f.PostAsync("/v1/databases/tenants", new { tenantId });
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        var createJson = await createRes.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        var dbName = createJson.GetProperty("databaseName").GetString()!;
        _f.RegisterDatabase(dbName);

        var getRes = await _f.GetAsync($"/v1/databases/tenants/{tenantId}");
        Assert.Equal(HttpStatusCode.OK, getRes.StatusCode);
        var summary = await getRes.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        Assert.Equal(tenantId.Replace("_", "-"), summary.GetProperty("tenantId").GetString());
        Assert.Equal(dbName, summary.GetProperty("databaseName").GetString());
        Assert.Equal("Active", summary.GetProperty("status").GetString());
    }

    [Fact]
    public async Task GetTenant_NonExistent_Returns404()
    {
        var res = await _f.GetAsync("/v1/databases/tenants/this-tenant-does-not-exist-12345");
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
    }

    [Fact]
    public async Task CreateDatabase_WithCustomRole_SetsRole()
    {
        var tenantId = $"test_{Guid.NewGuid():N}";
        var res = await _f.PostAsync("/v1/databases", new { tenantId, databaseRole = "db_datareader" });
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        var json = await res.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        Assert.Equal("DB_DATAREADER", json.GetProperty("databaseRole").GetString());

        _f.RegisterDatabase(json.GetProperty("databaseName").GetString()!);
    }

    [Fact]
    public async Task CreateDatabase_NormalizesTenantId()
    {
        var res = await _f.PostAsync("/v1/databases", new { tenantId = "Test_UPPERCASE_With_Spaces" });
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        var json = await res.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        Assert.Equal("test-uppercase-with-spaces", json.GetProperty("tenantId").GetString());

        _f.RegisterDatabase(json.GetProperty("databaseName").GetString()!);
    }

    #endregion
}
