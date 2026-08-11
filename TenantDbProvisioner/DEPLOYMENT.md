# TenantDbProvisioner Deployment

Esta guia describe el despliegue tecnico del servicio. Usa nombres genericos y
no contiene topologia, credenciales ni datos de clientes.

## Prerrequisitos

- Runtime .NET 8 compatible con el artefacto publicado.
- Acceso de red privado a SQL Server.
- Archivo de entorno protegido con:
  - `VCLOUD_DB_PROVISIONER_API_KEY`
  - `VCLOUD_DB_PROVISIONER_CONNECTION_STRING`
- Archivo `appsettings.Production.json` revisado para el ambiente destino.
- Tabla de metadatos con unicidad `(tenant_id, resource_key)`.

## Publicar el artefacto

Ejecutar desde la raiz del repositorio:

```powershell
dotnet publish TenantDbProvisioner\TenantDbProvisioner.csproj `
  -c Release `
  --no-restore `
  -o .\artifacts\tenant-db-provisioner
```

El directorio publicado es la unidad de despliegue. Copiarlo **de forma
recursiva**, no solo sus DLL de raiz. En particular, debe incluir `runtimes/`,
archivos `.deps.json`, `.runtimeconfig.json`, dependencias y recursos. Omitir
`runtimes/` puede impedir la carga de `Microsoft.Data.SqlClient` durante la
primera operacion SQL.

Verificar antes de transferir:

```powershell
dotnet build TenantDbProvisioner\TenantDbProvisioner.csproj --no-restore
Get-ChildItem .\artifacts\tenant-db-provisioner -Recurse
```

## Cambio reversible

1. Crear snapshot o backup del contenedor/host de destino.
2. Copiar el artefacto a un directorio de staging nuevo.
3. Conservar el archivo de configuracion productivo y el archivo de entorno;
   no reemplazarlos con defaults del repositorio.
4. Detener el servicio.
5. Renombrar el directorio activo a un nombre versionado de rollback.
6. Renombrar staging como directorio activo y ajustar propietario de ejecucion.
7. Iniciar el servicio.
8. Si falla el arranque o el health autenticado, detenerlo y restaurar el
   directorio de rollback. Reservar el snapshot para fallos que afecten datos o
   configuracion fuera del release.

Ejemplo de unidad systemd generica:

```ini
[Service]
User=<service-user>
WorkingDirectory=/opt/tenant-db-provisioner
EnvironmentFile=/etc/tenant-db-provisioner/provisioner.env
Environment=ASPNETCORE_ENVIRONMENT=Production
Environment=ASPNETCORE_URLS=http://<private-ip>:<port>
ExecStart=/usr/bin/dotnet /opt/tenant-db-provisioner/TenantDbProvisioner.dll
Restart=on-failure
```

## Verificacion posterior

1. Confirmar que systemd esta `active` y que el puerto privado escucha.
2. Consultar `GET /v1/databases/health` con una API key valida: debe devolver
   `200`.
3. En un tenant efimero, crear dos recursos con claves distintas.
4. Verificar que cada respuesta puede abrir su propia conexion SQL.
5. Listar los recursos del tenant y verificar cardinalidad `2`.
6. Repetir una clave de recurso y confirmar `409 Conflict`.
7. Eliminar bases, logins y metadatos de prueba mediante un procedimiento
   administrativo controlado.

No registrar respuestas de creacion completas: contienen credenciales.

## Rollback

Un rollback de binario se realiza reactivando el directorio de release anterior
y reiniciando el servicio. No usar `git reset --hard` como mecanismo operativo.

Si se modifico el esquema, restaurar primero desde el backup SQL validado. La
migracion baseline es aditiva, pero debe compararse con el esquema real antes
de ejecutarse.
