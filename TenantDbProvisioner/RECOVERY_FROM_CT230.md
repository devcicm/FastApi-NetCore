# Recuperacion de CT230

Esta rama recupera el source del servicio `tenant-db-provisioner.service` activo
sobre CT230 el 2026-08-11. Se realizo despues de crear el snapshot
`pre-source-recovery-20260811T013800Z` y un respaldo operativo fuera de Git.

## Procedencia verificable

- DLL recuperado: `TenantDbProvisioner.dll`
- SHA-256: `ec04d28d7f2df3b4f518650d7f31cb4359a2c22d09e5c24824b38ec0f28b36da`
- El PDB del despliegue se uso para recuperar contratos y tipos.
- El build sigue escuchando en red privada; este cambio no realiza despliegue.

## Contrato recuperado

- `POST /v1/databases` y `/v1/databases/tenants` crean una DB por
  `(tenantId, resourceKey)`.
- `GET /v1/databases/tenants/{tenantId}` lista todos los recursos DB del tenant.
- Los nombres se derivan de `SHA-256(tenantId:resourceKey)` y se retornan
  credenciales una sola vez al crear la DB.
- Se conservan allowlist IP, API key con comparacion de tiempo constante, limite
  de 10 provisiones/minuto, cuotas de archivos SQL y compensacion de DB/login
  ante fallo SQL.

## Migracion

`db/migrations/20260811_01_tenant_databases.sql` describe el baseline de
`vcloud_gateway.dbo.tenant_databases`. No se aplica automaticamente: primero se
compara con el esquema de CT500 y se hace backup SQL.

## Limite pendiente

El runtime guarda `databaseRole`, pero el contrato recuperado asigna `db_owner`
a cada usuario SQL. Mantenerlo asi preserva compatibilidad con CT230. Una futura
version debe convertir `databaseRole` en una allowlist de permisos reales y
migrarla con pruebas E2E.