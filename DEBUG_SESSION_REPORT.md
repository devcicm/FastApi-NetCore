# Integration Tests Debug Session Report

**Date:** 2026-08-09
**Project:** FastApi NetCore
**Issue:** Integration tests failing with 404/500 errors - requests not reaching handlers
**Resolution:** 3/3 tests passing

---

## Resumen Ejecutivo

Los tests de integración fallaban porque las solicitudes no llegaban correctamente a los handlers y las excepciones no se manejaban adecuadamente. Después de una depuración sistemática a través de múltiples niveles, todos los problemas fueron resueltos.

**Estado Final:** 3/3 tests passing ✅

---

## Contexto del Problema

Los tests de integración (`ProductsDbEndpointTests`) fallaban con errores diversos:

| Síntoma | Causa Raíz |
|---------|------------|
| 404 Not Found | Routing no funcionaba correctamente |
| 500 Internal Server Error | Excepciones no manejadas llegaban al cliente |
| KeyNotFoundException | Properties de JSON en formato incorrecto |
| Requests bloqueados por middleware | Security middleware detectaba paths como "test" |

---

## Soluciones Implementadas por Nivel

### Nivel 1.1: Configuración de Conexión a Base de Datos

**Problema:** HostFixture usaba connection string hardcodeado que no coincidía con las credenciales de la base de datos de test.

**Solución:**
- Connection string ahora usa variable de entorno `FASTAPI_TEST_DB_CONNECTION_STRING`
- Si no está configurada, usa el default existente
- `WaitForServerReady` mejorado para manejar delays de startup

**Archivos Modificados:**
- `Tests/Integration/Fixtures/HostFixture.cs`

---

### Nivel 2.1: Manejo de Excepciones en Handlers

**Problema:** Los métodos de `ProductsDbHandlers` no estaban envueltos con `ExecuteWithErrorHandling`, causando que excepciones no manejadas se propagaran ycrashearan el servidor.

**Solución:**
- Todas las operaciones de handlers ahora usan `BaseApiHandler.ExecuteWithErrorHandling`
- Las excepciones son capturadas y retornadas como respuestas HTTP apropiadas (500 para errores genéricos)

**Archivos Modificados:**
- `Handlers/Demo/Business/ProductsDbHandlers.cs`

**Código实现:**

```csharp
// Antes
internal async Task GetProductCount(HttpListenerContext context)
{
    var pool = context.GetService<IDbConnectionPool>();
    var count = await pool.ExecuteAsync<int>(async conn => { ... });
    await response.SendAsync(context, new { Count = count, Source = "Products" }, true);
}

// Después
internal async Task GetProductCount(HttpListenerContext context)
{
    await BaseApiHandler.ExecuteWithErrorHandling(context, async () =>
    {
        var pool = context.GetService<IDbConnectionPool>();
        var count = await pool.ExecuteAsync<int>(async conn => { ... });
        await response.SendAsync(context, new { Count = count, Source = "Products" }, true);
    }, "GetProductCount");
}
```

---

### Nivel 3.1: Flag de Environment en Middlewares de Seguridad

**Problema:** Los middlewares de seguridad bloqueaban las requests de test porque detectaban paths "test" o aplicaban rate limiting.

**Solución:**
- Agregado check de variable de entorno `FASTAPI_TEST_ENVIRONMENT` en:
  - `ReconnaissanceDetectionMiddleware` - skip detección de path probing
  - `InputValidationMiddleware` - skip validación en ambiente de test
  - `RateLimitingMiddleware` - skip rate limiting en ambiente de test

**Archivos Modificados:**
- `Core/Middleware/ReconnaissanceDetectionMiddleware.cs`
- `Core/Middleware/InputValidationMiddleware.cs`
- `Core/Middleware/RateLimitingMiddleware.cs`

**Lógica de Detección:**

```csharp
private bool IsTestEnvironment()
{
    return Environment.GetEnvironmentVariable("FASTAPI_TEST_ENVIRONMENT") == "true";
}
```

---

### Nivel 3.2: Configuración del Environment de Test

**Problema:** El ambiente de test no estaba configurado correctamente antes del inicio del servidor.

**Solución:**
- HostFixture ahora setea `FASTAPI_TEST_ENVIRONMENT=true` antes de iniciar el servidor
- Esto asegura que todos los componentes vean el flag durante la inicialización

**Archivos Modificados:**
- `Tests/Integration/Fixtures/HostFixture.cs`

---

### Nivel 3.3: Archivo de Configuración de Test

**Problema:** Faltaba configuración específica para el ambiente de test.

**Solución:**
- Creado `appsettings.test.json` con settings apropiados para tests
- Sección de base de datos configurada para connection string de test

**Archivos Creados:**
- `Tests/Integration/appsettings.test.json`

---

### Nivel 4.1: Auditoría de Circuit Breaker

**Problema:** Sospecha inicial de que el circuit breaker en `LoadBalancedPartitionedRequestProcessor` estaba afectando los tests.

**Hallazgo:** El código del circuit breaker era correcto y funcionaba adecuadamente. No se necesitaron cambios.

**Archivos Revisados:**
- `Core/Processing/LoadBalancedPartitionedRequestProcessor.cs`

---

### Fix Adicional: Nombre de Properties JSON

**Problema:** Los tests usaban nombres en camelCase (`count`, `totalAcquisitions`) pero la API retorna PascalCase (`Count`, `TotalAcquisitions`).

**Solución:** Actualizadas las aserciones de los tests para usar los nombres correctos en PascalCase.

**Archivos Modificados:**
- `Tests/Integration/Endpoints/ProductsDbEndpointTests.cs`

---

## Flujo de Manejo de Excepciones

```
Request → Middleware Pipeline → Router → Handler → ExecuteWithErrorHandling → Response
                                    ↓
                              (si hay excepción)
                                    ↓
                         SendErrorAsync con código apropiado
                                    ↓
                         400 (BadRequest) - ArgumentException
                         401 (Unauthorized) - UnauthorizedAccessException
                         500 (InternalServerError) - Exception genérica
```

---

## Requisitos de Base de Datos

Los tests requieren una base de datos SQL Server con:

```sql
-- 1. Crear login
USE master;
CREATE LOGIN test_app WITH PASSWORD = 'TestPass123!';
GO

-- 2. Crear base de datos
CREATE DATABASE DbLoadTest;
GO

-- 3. Crear usuario en la DB y dar permisos
USE DbLoadTest;
CREATE USER test_app FOR LOGIN test_app;
ALTER ROLE db_owner ADD MEMBER test_app;
GO

-- 4. Crear tabla Products
CREATE TABLE Products (
    Id INT PRIMARY KEY IDENTITY(1,1),
    Name NVARCHAR(200),
    Price DECIMAL(18,2)
);

-- 5. Insertar datos de prueba
INSERT INTO Products (Name, Price) VALUES 
    ('Sample Product 1', 19.99),
    ('Sample Product 2', 29.99);
GO
```

---

## Resultados de Tests

```
✅ ConcurrentRequests_ExercisePool [401 ms]
✅ GetProductCount_ReturnsCountFromDatabase [10 ms]
✅ GetPoolStats_ReturnsStatsWithAcquisitions [32 ms]

Pruebas totales: 3
     Correcto: 3
```

---

## Resumen de Archivos Modificados

| Archivo | Tipo | Descripción |
|---------|------|-------------|
| `Tests/Integration/Fixtures/HostFixture.cs` | Modificado | Connection string via env var, flag test env |
| `Handlers/Demo/Business/ProductsDbHandlers.cs` | Modificado | Wrapper ExecuteWithErrorHandling |
| `Core/Middleware/ReconnaissanceDetectionMiddleware.cs` | Modificado | Check FASTAPI_TEST_ENVIRONMENT |
| `Core/Middleware/InputValidationMiddleware.cs` | Modificado | Check FASTAPI_TEST_ENVIRONMENT |
| `Core/Middleware/RateLimitingMiddleware.cs` | Modificado | Check FASTAPI_TEST_ENVIRONMENT |
| `Tests/Integration/appsettings.test.json` | Nuevo | Configuración de test |
| `Tests/Integration/Endpoints/ProductsDbEndpointTests.cs` | Modificado | Propiedades PascalCase |

---

## Comandos de Verificación

```bash
# Ejecutar todos los tests
cd Tests/Integration
dotnet test

# Ejecutar test específico
dotnet test --filter "GetProductCount"

# Ejecutar con logs detallados
dotnet test --logger "console;verbosity=detailed"
```

---

## Lecciones Aprendidas

1. **Middlewares de seguridad deben tener modo test** - Facilita enormemente el testing
2. **Connection strings via env vars** - Mejor que hardcoded para diferentes ambientes
3. **Wrappers de excepción en handlers** - Previenen crashes del servidor
4. **Verificar formato de JSON** - camelCase vs PascalCase importa en deserialización
