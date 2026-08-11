# TenantDbProvisioner

Servicio ASP.NET Core 8 para aprovisionar recursos de SQL Server aislados por
`tenantId` y `resourceKey`. Es un componente de plataforma: no incluye logica
de producto, facturacion ni decisiones de negocio.

## Capacidades

- Crea una base y un login SQL por par `(tenantId, resourceKey)`.
- Permite cardinalidad `1:N`: un tenant puede tener varios recursos, por
  ejemplo `primary`, `analytics` o `reporting`.
- Genera nombres y usuarios deterministas a partir de un hash de
  `tenantId:resourceKey`.
- Persiste metadatos de aprovisionamiento y evita duplicados con una clave unica
  compuesta.
- Devuelve las credenciales solo en la respuesta de creacion.
- Compensa la base y login creados si una operacion SQL falla antes de finalizar.
- Protege todas las rutas con API key, allowlist de IP y limite de tasa.

## Contrato HTTP

Todas las rutas requieren el encabezado:

```http
X-Provisioner-Key: <api-key>
```

| Metodo | Ruta | Resultado |
| --- | --- | --- |
| `GET` | `/v1/databases/health` | Salud del proceso y conectividad SQL. |
| `POST` | `/v1/databases` | Crea un recurso de base de datos. |
| `POST` | `/v1/databases/tenants` | Alias de creacion. |
| `GET` | `/v1/databases/tenants/{tenantId}` | Lista recursos de un tenant. |

Ejemplo de creacion:

```json
{
  "tenantId": "example-tenant",
  "resourceKey": "primary",
  "databaseRole": "application"
}
```

La repeticion del mismo `(tenantId, resourceKey)` devuelve `409 Conflict`. Los
identificadores se restringen a minusculas, numeros y guiones.

## Configuracion

Variables obligatorias:

| Variable | Uso |
| --- | --- |
| `VCLOUD_DB_PROVISIONER_API_KEY` | Secreto para autenticar llamadas HTTP. |
| `VCLOUD_DB_PROVISIONER_CONNECTION_STRING` | Conexion con privilegios de aprovisionamiento en SQL Server. |

`appsettings.Production.json` configura `TenantDatabaseProvisioning`:

- `Enabled`
- `MetadataDatabase`
- `DatabasePrefix`
- limites de data, log y crecimiento
- `AllowedCallerIps`

No versionar valores reales de estas variables ni archivos de entorno.

## Metadatos SQL

El servicio espera una tabla de metadatos con, como minimo:

- `tenant_id`, `resource_key`, `database_role`
- `database_name`, `contained_username`
- `status`, `requested_at`, `ready_at`, `failure_reason`

Debe existir una restriccion unica sobre `(tenant_id, resource_key)`. La
migracion baseline esta en
[`db/migrations/20260811_01_tenant_databases.sql`](db/migrations/20260811_01_tenant_databases.sql).
Antes de aplicarla, comparar la tabla existente y respaldar la base de
metadatos.

## Desarrollo

```powershell
dotnet build TenantDbProvisioner\TenantDbProvisioner.csproj
dotnet run --project TenantDbProvisioner\TenantDbProvisioner.csproj
```

Las pruebas de integracion pueden crear bases y logins. Ejecutarlas solo contra
una instancia SQL aislada:

```powershell
dotnet test Tests\Provisioner.Integration\Tests.Provisioner.Integration.csproj
```

## Despliegue

La guia reproducible, incluyendo validacion y rollback, esta en
[`DEPLOYMENT.md`](DEPLOYMENT.md).

## Diseno tecnico

El contrato, middleware, controles de seguridad, idempotencia, compensacion y
limitaciones de portabilidad se documentan en
[FEATURE_TENANT_DATABASE_PROVISIONING.md](FEATURE_TENANT_DATABASE_PROVISIONING.md).
