using System.Data;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;

namespace VCloud.TenantDbProvisioner.Core;

public class TenantDatabaseProvisioner
{
    private readonly TenantDatabaseProvisioningOptions _options;
    private readonly string _connectionString;

    public TenantDatabaseProvisioner(
        IOptions<TenantDatabaseProvisioningOptions> options,
        string? connectionString = null)
    {
        _options = options.Value;
        _connectionString = connectionString
            ?? Environment.GetEnvironmentVariable("VCLOUD_DB_PROVISIONER_CONNECTION_STRING")
            ?? throw new InvalidOperationException(
                "VCLOUD_DB_PROVISIONER_CONNECTION_STRING environment variable is not set.");
    }

    public TenantDatabaseProvisioningOptions Options => _options;

    public async Task<bool> CheckHealthAsync()
    {
        try
        {
            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new SqlCommand("SELECT 1", conn);
            await cmd.ExecuteScalarAsync();
            return true;
        }
        catch
        {
            return false;
        }
    }

    public string NormalizeTenantId(string tenantId)
    {
        return tenantId.ToLowerInvariant()
            .Replace(" ", "-")
            .Replace("_", "-");
    }

    public string NormalizeDatabaseRole(string role)
    {
        return role?.ToUpperInvariant() ?? "DB_OWNER";
    }

    public async Task<TenantDatabaseResponse> CreateDatabaseAsync(CreateTenantDatabaseRequest request)
    {
        var normalizedTenantId = NormalizeTenantId(request.TenantId);
        var databaseName = $"{_options.DatabasePrefix}_{normalizedTenantId}";
        var databaseRole = NormalizeDatabaseRole(request.DatabaseRole);
        var dataSize = request.InitialDataSizeMb ?? _options.InitialDataSizeMb;
        var logSize = request.InitialLogSizeMb ?? _options.InitialLogSizeMb;
        var password = GeneratePassword();
        var username = $"{_options.DatabasePrefix}_{normalizedTenantId}_user";

        await using var masterConn = new SqlConnection(_connectionString);
        await masterConn.OpenAsync();

        var dbExists = await DatabaseExistsAsync(masterConn, databaseName);
        if (dbExists)
        {
            throw new TenantDatabaseAlreadyExistsException(normalizedTenantId, databaseName);
        }

        await CreateDatabaseAsync(masterConn, databaseName, dataSize, logSize);
        await CreateLoginAsync(masterConn, username, password);
        await AssignRoleAsync(masterConn, databaseName, username, databaseRole);
        await RegisterInMetadataAsync(masterConn, normalizedTenantId, databaseName, databaseRole, username);

        return new TenantDatabaseResponse
        {
            TenantId = normalizedTenantId,
            DatabaseName = databaseName,
            DatabasePrefix = _options.DatabasePrefix,
            DatabaseRole = databaseRole,
            Status = "Created",
            RequestedAt = DateTime.UtcNow,
            ReadyAt = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow
        };
    }

    public async Task<TenantDatabaseSummary> CreateTenantDatabaseAsync(CreateTenantDatabaseRequest request)
    {
        var response = await CreateDatabaseAsync(request);
        return new TenantDatabaseSummary
        {
            TenantId = response.TenantId,
            DatabaseName = response.DatabaseName,
            DatabasePrefix = response.DatabasePrefix,
            DatabaseRole = response.DatabaseRole,
            Status = response.Status,
            CreatedAt = response.CreatedAt,
            ReadyAt = response.ReadyAt
        };
    }

    public async Task<TenantDatabaseSummary?> GetTenantDatabaseSummaryAsync(string tenantId)
    {
        var normalizedTenantId = NormalizeTenantId(tenantId);
        var databaseName = $"{_options.DatabasePrefix}_{normalizedTenantId}";

        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();

        var query = $@"
            SELECT DatabaseName, DatabasePrefix, DatabaseRole, Status, DatabaseId, CreatedAt, ReadyAt
            FROM [{_options.MetadataDatabase}].[dbo].[TenantDatabases]
            WHERE TenantId = @tenantId";

        await using var cmd = new SqlCommand(query, conn);
        cmd.Parameters.AddWithValue("@tenantId", normalizedTenantId);
        await using var reader = await cmd.ExecuteReaderAsync();

        if (!await reader.ReadAsync())
            return null;

        return new TenantDatabaseSummary
        {
            TenantId = normalizedTenantId,
            DatabaseName = reader.GetString(0),
            DatabasePrefix = reader.GetString(1),
            DatabaseRole = reader.GetString(2),
            Status = reader.GetString(3),
            DatabaseId = reader.IsDBNull(4) ? null : reader.GetString(4),
            CreatedAt = reader.IsDBNull(5) ? null : reader.GetDateTime(5),
            ReadyAt = reader.IsDBNull(6) ? null : reader.GetDateTime(6)
        };
    }

    public async Task<bool> TryDropDatabaseAsync(string tenantId)
    {
        var normalizedTenantId = NormalizeTenantId(tenantId);
        var databaseName = $"{_options.DatabasePrefix}_{normalizedTenantId}";
        var username = $"{_options.DatabasePrefix}_{normalizedTenantId}_user";

        try
        {
            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            await DropUserAsync(conn, username, databaseName);
            await DropDatabaseAsync(conn, databaseName);
            await DeleteFromMetadataAsync(conn, normalizedTenantId);

            return true;
        }
        catch
        {
            return false;
        }
    }

    public async Task<bool> TryDropLoginAsync(string tenantId)
    {
        var normalizedTenantId = NormalizeTenantId(tenantId);
        var username = $"{_options.DatabasePrefix}_{normalizedTenantId}_user";

        try
        {
            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            var dropLoginCmd = $"DROP LOGIN [{username}]";
            await using var cmd = new SqlCommand(dropLoginCmd, conn);
            cmd.CommandText = dropLoginCmd;
            await cmd.ExecuteNonQueryAsync();

            return true;
        }
        catch
        {
            return false;
        }
    }

    private async Task<bool> DatabaseExistsAsync(SqlConnection conn, string databaseName)
    {
        await using var cmd = new SqlCommand(
            $"SELECT COUNT(*) FROM sys.databases WHERE name = @dbName", conn);
        cmd.Parameters.AddWithValue("@dbName", databaseName);
        var count = (int)(await cmd.ExecuteScalarAsync() ?? 0);
        return count > 0;
    }

    private async Task CreateDatabaseAsync(SqlConnection conn, string databaseName, int dataSizeMb, int logSizeMb)
    {
        var dataPath = await GetSqlServerDataPathAsync(conn);
        var sql = $@"
            CREATE DATABASE [{databaseName}]
            ON (NAME = [{databaseName}_data], FILENAME = '{dataPath}{databaseName}.mdf', SIZE = {dataSizeMb}MB, MAXSIZE = {_options.MaxDataSizeMb}MB, FILEGROWTH = {_options.FileGrowthMb}MB)
            LOG ON (NAME = [{databaseName}_log], FILENAME = '{dataPath}{databaseName}.ldf', SIZE = {logSizeMb}MB, MAXSIZE = {_options.MaxLogSizeMb}MB, FILEGROWTH = {_options.FileGrowthMb}MB)";
        await using var cmd = new SqlCommand(sql, conn);
        await cmd.ExecuteNonQueryAsync();
    }

    private static async Task<string> GetSqlServerDataPathAsync(SqlConnection conn)
    {
        await using var cmd = new SqlCommand(
            "SELECT TOP 1 LEFT(physical_name, LEN(physical_name) - CHARINDEX('\\', REVERSE(physical_name)) + 1) FROM sys.master_files WHERE database_id = 1 AND type_desc = 'ROWS'",
            conn);
        var result = await cmd.ExecuteScalarAsync();
        return result?.ToString() ?? throw new InvalidOperationException("Could not determine SQL Server data path.");
    }

    private async Task CreateLoginAsync(SqlConnection conn, string username, string password)
    {
        var createLogin = $"CREATE LOGIN [{username}] WITH PASSWORD = '{password}', DEFAULT_DATABASE = [master]";
        await using var cmd = new SqlCommand(createLogin, conn);
        await cmd.ExecuteNonQueryAsync();
    }

    private async Task AssignRoleAsync(SqlConnection conn, string databaseName, string username, string role)
    {
        var useDb = $"USE [{databaseName}]";
        await using var cmd = new SqlCommand(useDb, conn);
        await cmd.ExecuteNonQueryAsync();

        var createUser = $"CREATE USER [{username}] FOR LOGIN [{username}]";
        await using var userCmd = new SqlCommand(createUser, conn);
        await userCmd.ExecuteNonQueryAsync();

        var addRole = $"ALTER ROLE [{role}] ADD MEMBER [{username}]";
        await using var roleCmd = new SqlCommand(addRole, conn);
        await roleCmd.ExecuteNonQueryAsync();
    }

    private async Task RegisterInMetadataAsync(SqlConnection conn, string tenantId, string databaseName, string databaseRole, string username)
    {
        var useMeta = $"USE [{_options.MetadataDatabase}]";
        await using var cmdMeta = new SqlCommand(useMeta, conn);
        await cmdMeta.ExecuteNonQueryAsync();

        var insert = $@"
            INSERT INTO [dbo].[TenantDatabases] (TenantId, DatabaseName, DatabasePrefix, DatabaseRole, Status, CreatedAt, ReadyAt)
            VALUES (@tenantId, @dbName, @prefix, @role, 'Active', @createdAt, @readyAt)";
        await using var insCmd = new SqlCommand(insert, conn);
        insCmd.Parameters.AddWithValue("@tenantId", tenantId);
        insCmd.Parameters.AddWithValue("@dbName", databaseName);
        insCmd.Parameters.AddWithValue("@prefix", _options.DatabasePrefix);
        insCmd.Parameters.AddWithValue("@role", databaseRole);
        insCmd.Parameters.AddWithValue("@createdAt", DateTime.UtcNow);
        insCmd.Parameters.AddWithValue("@readyAt", DateTime.UtcNow);
        await insCmd.ExecuteNonQueryAsync();
    }

    private async Task DropUserAsync(SqlConnection conn, string username, string databaseName)
    {
        var useDb = $"USE [{databaseName}]";
        await using var cmd = new SqlCommand(useDb, conn);
        await cmd.ExecuteNonQueryAsync();

        var dropUser = $"DROP USER IF EXISTS [{username}]";
        await using var duCmd = new SqlCommand(dropUser, conn);
        await duCmd.ExecuteNonQueryAsync();
    }

    private async Task DropDatabaseAsync(SqlConnection conn, string databaseName)
    {
        var sql = $"DROP DATABASE IF EXISTS [{databaseName}]";
        await using var cmd = new SqlCommand(sql, conn);
        await cmd.ExecuteNonQueryAsync();
    }

    private async Task DeleteFromMetadataAsync(SqlConnection conn, string tenantId)
    {
        var useMeta = $"USE [{_options.MetadataDatabase}]";
        await using var cmdMeta = new SqlCommand(useMeta, conn);
        await cmdMeta.ExecuteNonQueryAsync();

        var delete = "DELETE FROM [dbo].[TenantDatabases] WHERE TenantId = @tenantId";
        await using var delCmd = new SqlCommand(delete, conn);
        delCmd.Parameters.AddWithValue("@tenantId", tenantId);
        await delCmd.ExecuteNonQueryAsync();
    }

    private static string GeneratePassword(int length = 16)
    {
        const string chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789!@#$%^&*";
        var password = new StringBuilder();
        using var rng = RandomNumberGenerator.Create();
        var bytes = new byte[length];
        rng.GetBytes(bytes);
        for (int i = 0; i < length; i++)
            password.Append(chars[bytes[i] % chars.Length]);
        return password.ToString();
    }
}
