using System;

namespace VCloud.TenantDbProvisioner.Core;

public sealed class TenantDatabaseAlreadyExistsException : Exception
{
	public string TenantId { get; }

	public string ResourceKey { get; }

	public string DatabaseName { get; }

	public TenantDatabaseAlreadyExistsException(string tenantId, string resourceKey, string databaseName)
	{
		TenantId = tenantId;
		ResourceKey = resourceKey;
		DatabaseName = databaseName;
	}
}
