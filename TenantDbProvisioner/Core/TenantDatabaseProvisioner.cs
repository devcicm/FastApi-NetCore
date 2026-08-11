using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace VCloud.TenantDbProvisioner.Core;

public sealed class TenantDatabaseProvisioner
{
	private sealed record DatabaseNames(string DatabaseName, string Username, string DataLogicalName, string LogLogicalName);

	private static readonly Regex TenantIdPattern = new Regex("^[a-z0-9](?:[a-z0-9-]{1,46}[a-z0-9])$", RegexOptions.Compiled);

	private static readonly Regex ResourceKeyPattern = new Regex("^[a-z0-9](?:[a-z0-9-]{0,46}[a-z0-9])$", RegexOptions.Compiled);

	private readonly TenantDatabaseProvisioningOptions _options;

	private readonly string _connectionString;

	private readonly ILogger<TenantDatabaseProvisioner> _logger;

	public TenantDatabaseProvisioner(IOptions<TenantDatabaseProvisioningOptions> options, ILogger<TenantDatabaseProvisioner> logger)
	{
		_options = options.Value;
		_logger = logger;
		_connectionString = Environment.GetEnvironmentVariable("VCLOUD_DB_PROVISIONER_CONNECTION_STRING") ?? string.Empty;
	}

	public async Task<bool> CheckHealthAsync(CancellationToken cancellationToken)
	{
		if (!_options.Enabled || string.IsNullOrWhiteSpace(_connectionString))
		{
			return false;
		}
		try
		{
			bool result;
			await using (SqlConnection connection = new SqlConnection(BuildConnectionString("master")))
			{
				await connection.OpenAsync(cancellationToken);
				bool flag;
				await using (SqlCommand command = new SqlCommand("SELECT 1;", connection))
				{
					await command.ExecuteScalarAsync(cancellationToken);
					flag = true;
				}
				result = flag;
			}
			return result;
		}
		catch (SqlException exception)
		{
			_logger.LogWarning(exception, "Tenant database provisioner health check failed.");
			return false;
		}
	}

	public async Task<TenantDatabaseResponse> CreateAsync(string? requestedTenantId, string? requestedResourceKey, string? requestedDatabaseRole, CancellationToken cancellationToken)
	{
		if (!_options.Enabled || string.IsNullOrWhiteSpace(_connectionString))
		{
			throw new InvalidOperationException("Tenant database provisioning is disabled.");
		}
		string tenantId = NormalizeTenantId(requestedTenantId);
		string resourceKey = NormalizeResourceKey(requestedResourceKey);
		string databaseRole = NormalizeDatabaseRole(requestedDatabaseRole);
		DatabaseNames naming = BuildNames(tenantId, resourceKey);
		string password = GeneratePassword();
		TenantDatabaseResponse result;
		await using (SqlConnection metadataConnection = new SqlConnection(BuildConnectionString(_options.MetadataDatabase)))
		{
			await metadataConnection.OpenAsync(cancellationToken);
			await using (SqlCommand existingCommand = new SqlCommand("SELECT id, database_name FROM dbo.tenant_databases WHERE tenant_id = @tenantId AND resource_key = @resourceKey;", metadataConnection))
			{
				existingCommand.Parameters.AddWithValue("@tenantId", tenantId);
				existingCommand.Parameters.AddWithValue("@resourceKey", resourceKey);
				await using SqlDataReader reader = await existingCommand.ExecuteReaderAsync(cancellationToken);
				if (await reader.ReadAsync(cancellationToken))
				{
					throw new TenantDatabaseAlreadyExistsException(tenantId, resourceKey, reader.GetString(1));
				}
			}
			bool databaseCreated = false;
			bool loginCreated = false;
			try
			{
				await using (SqlConnection masterConnection = new SqlConnection(BuildConnectionString("master")))
				{
					await masterConnection.OpenAsync(cancellationToken);
					string cmdText = $"CREATE DATABASE {QuoteIdentifier(naming.DatabaseName)} CONTAINMENT = PARTIAL\nON PRIMARY (NAME = N'{naming.DataLogicalName}', FILENAME = N'/var/opt/mssql/data/{naming.DatabaseName}.mdf', SIZE = {_options.InitialDataSizeMb}MB, FILEGROWTH = {_options.FileGrowthMb}MB, MAXSIZE = {_options.MaxDataSizeMb}MB)\nLOG ON (NAME = N'{naming.LogLogicalName}', FILENAME = N'/var/opt/mssql/data/{naming.DatabaseName}_log.ldf', SIZE = {_options.InitialLogSizeMb}MB, FILEGROWTH = {_options.FileGrowthMb}MB, MAXSIZE = {_options.MaxLogSizeMb}MB);\nALTER DATABASE {QuoteIdentifier(naming.DatabaseName)} SET RECOVERY SIMPLE;";
					await using SqlCommand existingCommand = new SqlCommand(cmdText, masterConnection)
					{
						CommandTimeout = 60
					};
					await existingCommand.ExecuteNonQueryAsync(cancellationToken);
					databaseCreated = true;
					string cmdText2 = $"CREATE LOGIN {QuoteIdentifier(naming.Username)}\nWITH PASSWORD = N'{password}', CHECK_POLICY = ON, CHECK_EXPIRATION = OFF,\nDEFAULT_DATABASE = {QuoteIdentifier(naming.DatabaseName)};";
					await using SqlCommand createLoginCommand = new SqlCommand(cmdText2, masterConnection);
					await createLoginCommand.ExecuteNonQueryAsync(cancellationToken);
					loginCreated = true;
				}
				await using (SqlConnection masterConnection = new SqlConnection(BuildConnectionString(naming.DatabaseName)))
				{
					await masterConnection.OpenAsync(cancellationToken);
					string cmdText3 = $"CREATE USER {QuoteIdentifier(naming.Username)} FOR LOGIN {QuoteIdentifier(naming.Username)} WITH DEFAULT_SCHEMA = [dbo];\nALTER ROLE [db_owner] ADD MEMBER {QuoteIdentifier(naming.Username)};";
					await using SqlCommand createLoginCommand = new SqlCommand(cmdText3, masterConnection);
					await createLoginCommand.ExecuteNonQueryAsync(cancellationToken);
				}
				long databaseId;
				await using (SqlCommand createLoginCommand = new SqlCommand("INSERT INTO dbo.tenant_databases (tenant_id, resource_key, database_role, database_name, contained_username, status, requested_at, ready_at) OUTPUT INSERTED.id VALUES (@tenantId, @resourceKey, @databaseRole, @databaseName, @username, N'ready', SYSUTCDATETIME(), SYSUTCDATETIME());", metadataConnection))
				{
					createLoginCommand.Parameters.AddWithValue("@tenantId", tenantId);
					createLoginCommand.Parameters.AddWithValue("@resourceKey", resourceKey);
					createLoginCommand.Parameters.AddWithValue("@databaseRole", databaseRole);
					createLoginCommand.Parameters.AddWithValue("@databaseName", naming.DatabaseName);
					createLoginCommand.Parameters.AddWithValue("@username", naming.Username);
					databaseId = Convert.ToInt64(await createLoginCommand.ExecuteScalarAsync(cancellationToken));
				}
				result = BuildResponse(databaseId, tenantId, resourceKey, databaseRole, naming, password);
			}
			catch (SqlException exception)
			{
				_logger.LogError(exception, "Tenant database provisioning failed for {TenantId}.", tenantId);
				if (databaseCreated)
				{
					await TryDropDatabaseAsync(naming.DatabaseName, cancellationToken);
				}
				if (loginCreated)
				{
					await TryDropLoginAsync(naming.Username, cancellationToken);
				}
				throw new InvalidOperationException("Tenant database provisioning failed.");
			}
		}
		return result;
	}

	public async Task<IReadOnlyList<TenantDatabaseSummary>> ListAsync(string? requestedTenantId, CancellationToken cancellationToken)
	{
		string tenantId = NormalizeTenantId(requestedTenantId);
		IReadOnlyList<TenantDatabaseSummary> result;
		await using (SqlConnection connection = new SqlConnection(BuildConnectionString(_options.MetadataDatabase)))
		{
			await connection.OpenAsync(cancellationToken);
			IReadOnlyList<TenantDatabaseSummary> readOnlyList2;
			await using (SqlCommand command = new SqlCommand("SELECT id, tenant_id, resource_key, database_role, database_name, contained_username, status, requested_at, ready_at, failure_reason FROM dbo.tenant_databases WHERE tenant_id = @tenantId ORDER BY id;", connection))
			{
				command.Parameters.AddWithValue("@tenantId", tenantId);
				IReadOnlyList<TenantDatabaseSummary> readOnlyList;
				await using (SqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken))
				{
					List<TenantDatabaseSummary> results = new List<TenantDatabaseSummary>();
					while (await reader.ReadAsync(cancellationToken))
					{
						results.Add(new TenantDatabaseSummary(reader.GetInt64(0), reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.GetString(4), reader.GetString(5), reader.GetString(6), new DateTimeOffset(reader.GetDateTime(7), TimeSpan.Zero), reader.IsDBNull(8) ? ((DateTimeOffset?)null) : new DateTimeOffset?(new DateTimeOffset(reader.GetDateTime(8), TimeSpan.Zero)), reader.IsDBNull(9) ? null : reader.GetString(9)));
					}
					readOnlyList = results;
				}
				readOnlyList2 = readOnlyList;
			}
			result = readOnlyList2;
		}
		return result;
	}

	private TenantDatabaseResponse BuildResponse(long databaseId, string tenantId, string resourceKey, string databaseRole, DatabaseNames naming, string password)
	{
		string connectionString = new SqlConnectionStringBuilder(BuildConnectionString(naming.DatabaseName))
		{
			UserID = naming.Username,
			Password = password,
			InitialCatalog = naming.DatabaseName
		}.ConnectionString;
		return new TenantDatabaseResponse(databaseId, tenantId, resourceKey, databaseRole, naming.DatabaseName, "192.168.100.15", 1433, naming.Username, password, connectionString, DateTimeOffset.UtcNow);
	}

	private async Task TryDropDatabaseAsync(string databaseName, CancellationToken cancellationToken)
	{
		_ = 3;
		try
		{
			await using SqlConnection connection = new SqlConnection(BuildConnectionString("master"));
			await connection.OpenAsync(cancellationToken);
			string cmdText = $"ALTER DATABASE {QuoteIdentifier(databaseName)} SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE {QuoteIdentifier(databaseName)};";
			await using SqlCommand command = new SqlCommand(cmdText, connection);
			await command.ExecuteNonQueryAsync(cancellationToken);
		}
		catch (SqlException exception)
		{
			_logger.LogCritical(exception, "Failed to clean up partial tenant database {DatabaseName}.", databaseName);
		}
	}

	private async Task TryDropLoginAsync(string username, CancellationToken cancellationToken)
	{
		_ = 3;
		try
		{
			await using SqlConnection connection = new SqlConnection(BuildConnectionString("master"));
			await connection.OpenAsync(cancellationToken);
			string cmdText = $"IF SUSER_ID(N'{username}') IS NOT NULL DROP LOGIN {QuoteIdentifier(username)};";
			await using SqlCommand command = new SqlCommand(cmdText, connection);
			await command.ExecuteNonQueryAsync(cancellationToken);
		}
		catch (SqlException exception)
		{
			_logger.LogCritical(exception, "Failed to clean up partial tenant login {Username}.", username);
		}
	}

	private string BuildConnectionString(string database)
	{
		SqlConnectionStringBuilder sqlConnectionStringBuilder = new SqlConnectionStringBuilder(_connectionString)
		{
			InitialCatalog = database,
			Encrypt = true,
			TrustServerCertificate = true,
			ConnectTimeout = 10
		};
		return sqlConnectionStringBuilder.ConnectionString;
	}

	private static string NormalizeTenantId(string? tenantId)
	{
		string text = tenantId?.Trim().ToLowerInvariant() ?? string.Empty;
		if (!TenantIdPattern.IsMatch(text))
		{
			throw new ArgumentException("tenantId must contain 3-48 lowercase letters, numbers or hyphens.");
		}
		return text;
	}

	private static string NormalizeResourceKey(string? resourceKey)
	{
		string text = (string.IsNullOrWhiteSpace(resourceKey) ? "primary" : resourceKey.Trim().ToLowerInvariant());
		if (!ResourceKeyPattern.IsMatch(text))
		{
			throw new ArgumentException("resourceKey must contain 2-48 lowercase letters, numbers or hyphens.");
		}
		return text;
	}

	private static string NormalizeDatabaseRole(string? databaseRole)
	{
		string text = (string.IsNullOrWhiteSpace(databaseRole) ? "application" : databaseRole.Trim().ToLowerInvariant());
		if (!ResourceKeyPattern.IsMatch(text))
		{
			throw new ArgumentException("databaseRole must contain 2-48 lowercase letters, numbers or hyphens.");
		}
		return text;
	}

	private DatabaseNames BuildNames(string tenantId, string resourceKey)
	{
		string text = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(tenantId + ":" + resourceKey))).ToLowerInvariant().Substring(0, 12);
		string value = (tenantId + "_" + resourceKey).Replace('-', '_');
		string text2 = $"{_options.DatabasePrefix}_{value}_{text}";
		string text3 = ((text2.Length <= 100) ? text2 : (_options.DatabasePrefix + "_" + text));
		return new DatabaseNames(text3, "u_" + text, text3 + "_data", text3 + "_log");
	}

	private static string GeneratePassword()
	{
		return "Vg!" + Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
	}

	private static string QuoteIdentifier(string value)
	{
		return "[" + value.Replace("]", "]]", StringComparison.Ordinal) + "]";
	}
}
