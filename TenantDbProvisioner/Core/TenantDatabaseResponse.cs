using System;

namespace VCloud.TenantDbProvisioner.Core;

public sealed record TenantDatabaseResponse(long DatabaseId, string TenantId, string ResourceKey, string DatabaseRole, string DatabaseName, string Host, int Port, string Username, string Password, string ConnectionString, DateTimeOffset CreatedAt);
