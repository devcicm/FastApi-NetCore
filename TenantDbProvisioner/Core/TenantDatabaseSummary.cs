using System;

namespace VCloud.TenantDbProvisioner.Core;

public sealed record TenantDatabaseSummary(long DatabaseId, string TenantId, string ResourceKey, string DatabaseRole, string DatabaseName, string Username, string Status, DateTimeOffset RequestedAt, DateTimeOffset? ReadyAt, string? FailureReason);
