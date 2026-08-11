-- CT230 TenantDbProvisioner recovery baseline.
-- One database per (tenant_id, resource_key); safe to apply only after reviewing the live schema.
USE [vcloud_gateway];
GO
IF OBJECT_ID(N'dbo.tenant_databases', N'U') IS NULL
BEGIN
  CREATE TABLE dbo.tenant_databases (
    id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_tenant_databases PRIMARY KEY,
    tenant_id NVARCHAR(48) NOT NULL,
    resource_key NVARCHAR(48) NOT NULL,
    database_role NVARCHAR(48) NOT NULL,
    database_name NVARCHAR(128) NOT NULL,
    contained_username NVARCHAR(128) NOT NULL,
    status NVARCHAR(32) NOT NULL,
    requested_at DATETIME2 NOT NULL CONSTRAINT DF_tenant_databases_requested_at DEFAULT SYSUTCDATETIME(),
    ready_at DATETIME2 NULL,
    failure_reason NVARCHAR(2048) NULL,
    CONSTRAINT UQ_tenant_databases_tenant_resource UNIQUE (tenant_id, resource_key),
    CONSTRAINT UQ_tenant_databases_database_name UNIQUE (database_name)
  );
END
GO