-- =====================================================
-- Setup idempotente para TenantDbProvisioner Tests
-- Ejecutar una vez antes de las pruebas de integración
-- Todo contra SQL Server LOCAL (no toca Proxmox)
-- =====================================================

USE master;
GO

-- 1. Login dedicado para el provisioner de tests
IF NOT EXISTS (SELECT 1 FROM sys.server_principals WHERE name = 'vct_test_provisioner')
BEGIN
    CREATE LOGIN [vct_test_provisioner]
        WITH PASSWORD = 'Vct!TestProvisioner2026',
        CHECK_POLICY = OFF,
        DEFAULT_DATABASE = master;
    PRINT 'Login vct_test_provisioner created.';
END
ELSE
    PRINT 'Login vct_test_provisioner already exists.';

-- Roles necesarios para el provisioner:
--   dbcreator  -> CREATE DATABASE
--   securityadmin -> CREATE LOGIN (tenant logins)
ALTER SERVER ROLE dbcreator ADD MEMBER [vct_test_provisioner];
ALTER SERVER ROLE securityadmin ADD MEMBER [vct_test_provisioner];
PRINT 'Roles dbcreator + securityadmin granted to vct_test_provisioner.';
GO

-- 2. Metadata DB vcloud_gateway
IF DB_ID('vcloud_gateway') IS NULL
BEGIN
    CREATE DATABASE vcloud_gateway;
    PRINT 'Database vcloud_gateway created.';
END
ELSE
    PRINT 'Database vcloud_gateway already exists.';
GO

USE vcloud_gateway;
GO

-- 3. Tabla TenantDatabases
IF OBJECT_ID('dbo.TenantDatabases', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.TenantDatabases (
        TenantId        NVARCHAR(128)  NOT NULL PRIMARY KEY,
        DatabaseName    NVARCHAR(256) NOT NULL,
        DatabasePrefix  NVARCHAR(32)  NOT NULL,
        DatabaseRole    NVARCHAR(64)  NOT NULL,
        Status          NVARCHAR(32)  NOT NULL,
        DatabaseId      NVARCHAR(64)  NULL,
        CreatedAt       DATETIME2     NOT NULL DEFAULT GETUTCDATE(),
        ReadyAt         DATETIME2     NULL
    );
    PRINT 'Table TenantDatabases created.';
END
ELSE
    PRINT 'Table TenantDatabases already exists.';
GO

-- 4. Permisos del login en la metadata DB
USE vcloud_gateway;
GO
IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = 'vct_test_provisioner')
BEGIN
    CREATE USER [vct_test_provisioner] FOR LOGIN [vct_test_provisioner];
    PRINT 'User vct_test_provisioner created in vcloud_gateway.';
END
ELSE
    PRINT 'User vct_test_provisioner already exists in vcloud_gateway.';

ALTER ROLE db_owner ADD MEMBER [vct_test_provisioner];
PRINT 'db_owner granted to vct_test_provisioner in vcloud_gateway.';
GO

-- 5. Cleanup de objetos de test previos (aislamiento)
-- Solo limpia objetos con prefijo de test para no afectar datos reales
DECLARE @sql NVARCHAR(MAX) = N'';

-- Limpiar logins de test
SELECT @sql += 'DROP LOGIN [' + name + '];'
FROM sys.server_principals
WHERE name LIKE 'vct_test_%'
  AND name <> 'vct_test_provisioner';

IF LEN(@sql) > 0
BEGIN
    EXEC sp_executesql @sql;
    PRINT 'Test logins cleaned up.';
END

PRINT 'Setup complete. vct_test_provisioner ready.';
GO
