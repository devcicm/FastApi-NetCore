# TenantDbProvisioner

**Servicio REST de aprovisionamiento de bases de datos multi-tenant para SQL Server.**

## Propósito

TenantDbProvisioner es un microservicio ASP.NET Core 8 que expone una API REST segura para crear y gestionar bases de datos SQL Server aisladas por tenant. Cada tenant recibe su propia base de datos, usuario SQL dedicado y rol configurable.

## Arquitectura

```
┌──────────────────────────────────────────────────────┐
│                  TenantDbProvisioner                   │
│                  (ASP.NET Core 8)                    │
├──────────────────────────────────────────────────────┤
│  Rate Limiter (100 req/min por IP)                   │
│  Middleware Auth (API Key + IP Whitelist)            │
│  TenantDatabaseProvisioner                            │
│    ├── NormalizeTenantId()                           │
│    ├── CreateDatabaseAsync()                         │
│    ├── CreateTenantDatabaseAsync()                    │
│    ├── GetTenantDatabaseSummaryAsync()                │
│    └── TryDropDatabaseAsync()                        │
├──────────────────────────────────────────────────────┤
│  SQL Server (master)                                 │
│  ├── CREATE DATABASE vct_{tenant}                   │
│  ├── CREATE LOGIN vct_{tenant}_user                 │
│  └── ALTER ROLE ... ADD MEMBER ...                   │
│                                                       │
│  vcloud_gateway (metadata)                           │
│  └── TenantDatabases (TenantId, DatabaseName, ...)   │
└──────────────────────────────────────────────────────┘
```

## Endpoints

| Método | Ruta | Descripción |
|--------|------|-------------|
| `GET` | `/v1/databases/health` | Health check del servicio y conexión SQL |
| `POST` | `/v1/databases` | Crear base de datos y login para un tenant |
| `POST` | `/v1/databases/tenants` | Alias de `/v1/databases` |
| `GET` | `/v1/databases/tenants/{tenantId}` | Obtener resumen del tenant |

## Autenticación

Todas las requests requieren:

1. **Header `X-Provisioner-Key`**: API key configurada en `VCLOUD_DB_PROVISIONER_API_KEY`
2. **IP permitida**: La IP del cliente debe estar en `AllowedCallerIps` (configurable con `*` para permitir cualquier IP)

Respuesta sin autenticación: `403 Forbidden`

## Modelos

### CreateTenantDatabaseRequest
```json
{
  "tenantId": "acme-corp",
  "databaseRole": "DB_OWNER",
  "initialDataSizeMb": 100,
  "initialLogSizeMb": 50
}
```

| Campo | Tipo | Default | Descripción |
|-------|------|---------|-------------|
| `tenantId` | string | **requerido** | Identificador único del tenant |
| `databaseRole` | string | `DB_OWNER` | Rol SQL: `DB_OWNER`, `DB_DATAREADER`, `DB_DATAWRITER` |
| `initialDataSizeMb` | int? | 100 | Tamaño inicial data en MB |
| `initialLogSizeMb` | int? | 50 | Tamaño inicial log en MB |

### TenantDatabaseResponse
```json
{
  "tenantId": "acme-corp",
  "databaseName": "vct_acme-corp",
  "databasePrefix": "vct",
  "databaseRole": "DB_OWNER",
  "status": "Created",
  "requestedAt": "2026-08-09T12:00:00Z",
  "readyAt": "2026-08-09T12:00:01Z",
  "createdAt": "2026-08-09T12:00:01Z"
}
```

### TenantDatabaseSummary
```json
{
  "tenantId": "acme-corp",
  "databaseName": "vct_acme-corp",
  "databasePrefix": "vct",
  "databaseRole": "DB_OWNER",
  "status": "Active",
  "databaseId": null,
  "createdAt": "2026-08-09T12:00:00Z",
  "readyAt": "2026-08-09T12:00:01Z"
}
```

## Configuración

### Variables de Entorno

| Variable | Descripción |
|----------|-------------|
| `VCLOUD_DB_PROVISIONER_API_KEY` | API key para autenticación |
| `VCLOUD_DB_PROVISIONER_CONNECTION_STRING` | Connection string a SQL Server (master DB) |

### appsettings.json

```json
{
  "TenantDatabaseProvisioning": {
    "DatabasePrefix": "vct",
    "MetadataDatabase": "vcloud_gateway",
    "InitialDataSizeMb": 100,
    "InitialLogSizeMb": 50,
    "MaxDataSizeMb": 5120,
    "MaxLogSizeMb": 1024,
    "FileGrowthMb": 64,
    "AllowedCallerIps": ["*"]
  }
}
```

| Campo | Default | Descripción |
|-------|---------|-------------|
| `DatabasePrefix` | `vct` | Prefijo para nombres de DBs y logins |
| `MetadataDatabase` | `vcloud_gateway` | DB de metadatos |
| `InitialDataSizeMb` | 100 | Tamaño data inicial |
| `InitialLogSizeMb` | 50 | Tamaño log inicial |
| `MaxDataSizeMb` | 5120 | Tamaño máximo data |
| `MaxLogSizeMb` | 1024 | Tamaño máximo log |
| `FileGrowthMb` | 64 | Crecimiento automático |
| `AllowedCallerIps` | `["*"]` | IPs permitidas (o `*` para todas) |

## Instalación

### 1. Setup de SQL Server (ejecutar una vez)

```bash
sqlcmd -S localhost -E -i Tests/Provisioner.Integration/setup.sql
```

Esto crea:
- Login `vct_test_provisioner` con roles `dbcreator` + `securityadmin`
- Database `vcloud_gateway`
- Tabla `dbo.TenantDatabases`
- Permisos necesarios

### 2. Ejecutar el servicio

```bash
cd TenantDbProvisioner
dotnet run
```

El servicio escucha en `http://localhost:5000` por defecto.

### 3. Configurar variables de entorno

```powershell
$env:VCLOUD_DB_PROVISIONER_API_KEY="mi-api-key-secreta"
$env:VCLOUD_DB_PROVISIONER_CONNECTION_STRING="Server=localhost;Database=master;User Id=vct_test_provisioner;Password=Vct!TestProvisioner2026;TrustServerCertificate=True;"
```

## Uso con cURL

### Health check
```bash
curl -X GET http://localhost:5000/v1/databases/health \
  -H "X-Provisioner-Key: mi-api-key-secreta"
```

### Crear tenant
```bash
curl -X POST http://localhost:5000/v1/databases \
  -H "X-Provisioner-Key: mi-api-key-secreta" \
  -H "Content-Type: application/json" \
  -d '{"tenantId": "acme-corp", "databaseRole": "DB_OWNER"}'
```

### Obtener resumen de tenant
```bash
curl -X GET http://localhost:5000/v1/databases/tenants/acme-corp \
  -H "X-Provisioner-Key: mi-api-key-secreta"
```

## Testing

El proyecto incluye tests de integración en `Tests/Provisioner.Integration/`.

### Requisitos
- SQL Server local (Windows Authentication o login `vct_test_provisioner`)
- Database `vcloud_gateway` con tabla `TenantDatabases`

### Ejecutar tests
```bash
dotnet test Tests/Provisioner.Integration/Tests.Provisioner.Integration.csproj
```

### Tests incluidos

| Test | Descripción |
|------|-------------|
| `Health_NoApiKey_Returns403` | Sin API key → 403 |
| `Health_WrongApiKey_Returns403` | API key incorrecta → 403 |
| `Health_CorrectApiKey_ReturnsHealthy` | API key correcta → 200 |
| `CreateDatabase_EmptyTenantId_ReturnsBadRequest` | TenantId vacío → 400 |
| `CreateDatabase_MissingTenantId_ReturnsBadRequest` | TenantId faltante → 400 |
| `CreateDatabase_ValidRequest_CreatesDatabaseAndLogin` | Creación exitosa de DB + login |
| `CreateDatabase_DuplicateTenant_Returns400` | Tenant duplicado → 400 |
| `GetTenant_ExistingTenant_ReturnsSummary` | GET de tenant existente → 200 |
| `GetTenant_NonExistent_Returns404` | GET de tenant inexistente → 404 |
| `CreateDatabase_WithCustomRole_SetsRole` | Rol personalizado aplicado correctamente |
| `CreateDatabase_NormalizesTenantId` | Normalización de TenantId (underscores, mayúsculas) |

## Aislamiento

- **Prefijo dedicado**: Todos los objetos de test usan prefijo `vct_test_` / tenants `test_*`
- **Login dedicado**: `vct_test_provisioner` con roles mínimos (`dbcreator` + `securityadmin`)
- **Cleanup automático**: El fixture limpia DBs y logins al terminar cada test
- **Metadata aislada**: Solo se eliminan filas con `TenantId LIKE 'test_%'`

## Estructura del Proyecto

```
TenantDbProvisioner/
├── Program.cs                          # Entry point + WebApplicationFactory
├── Core/
│   ├── TenantDatabaseProvisioner.cs    # Lógica de aprovisionamiento
│   ├── TenantDatabaseProvisioningOptions.cs
│   └── TenantDatabaseProvisioningModels.cs
├── appsettings.json
└── TenantDbProvisioner.csproj

Tests/Provisioner.Integration/
├── TenantDbProvisionerFixture.cs      # WebApplicationFactory + setup/cleanup
├── TenantDatabaseProvisionerTests.cs  # Suite de tests
├── setup.sql                          # Script de setup idempotente
└── Tests.Provisioner.Integration.csproj
```
