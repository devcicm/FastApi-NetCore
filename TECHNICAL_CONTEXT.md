# CONTEXTO TÉCNICO COMPLETO - FastApi-NetCore Framework

## INFORMACIÓN GENERAL DEL PROYECTO

**Nombre**: FastApi-NetCore
**Versión**: 1.0.0
**Plataforma**: .NET 8.0
**Lenguaje**: C# 12
**Tipo**: Framework web personalizado de alto rendimiento
**Propósito**: Proyecto educativo/experimental
**Líneas de código**: ~20,610
**Licencia**: MIT

## ARQUITECTURA FUNDAMENTAL

### Tecnología Base
- **HTTP Server**: `System.Net.HttpListener` (NO usa ASP.NET Core/Kestrel)
- **Dependency Injection**: Microsoft.Extensions.DependencyInjection
- **Hosting**: Microsoft.Extensions.Hosting (IHostedService)
- **Configuración**: Microsoft.Extensions.Configuration con appsettings.json

### Dependencias Principales
```xml
<PackageReference Include="Microsoft.Extensions.Hosting" Version="9.0.8" />
<PackageReference Include="System.IdentityModel.Tokens.Jwt" Version="8.14.0" />
<PackageReference Include="Microsoft.CodeAnalysis.CSharp" Version="4.8.0" />
```

## ESTRUCTURA DE DIRECTORIOS Y COMPONENTES

```
FastApi-NetCore/
├── Core/                                    # Núcleo del framework
│   ├── Services/
│   │   └── Http/
│   │       └── HttpService.cs              # HttpTunnelService - Servicio HTTP principal
│   ├── Configuration/
│   │   ├── ConfigurationManager.cs         # Gestión de configuración
│   │   ├── ServerConfig.cs                 # Configuración del servidor
│   │   ├── CredentialConfig.cs             # Configuración de autenticación
│   │   ├── RateLimitConfig.cs              # Configuración de rate limiting
│   │   └── ApiKeyConfig.cs                 # Configuración de API keys
│   ├── Interfaces/
│   │   ├── IHttpRouter.cs                  # Contrato del router
│   │   ├── ILoggerService.cs               # Contrato de logging
│   │   ├── ICredentialService.cs           # Contrato de credenciales
│   │   ├── IRateLimitService.cs            # Contrato de rate limiting
│   │   └── IApiKeyService.cs               # Contrato de API keys
│   ├── Attributes/
│   │   ├── RouteConfigurationAttribute.cs  # [RouteConfiguration("/path", GET)]
│   │   ├── AuthorizeAttribute.cs           # [Authorize(Type=JWT, Roles="Admin")]
│   │   ├── IpRangeAttribute.cs             # [IpRange(new[] {"127.0.0.1"})]
│   │   └── RateLimitAttribute.cs           # [RateLimit(100, 60)]
│   ├── Utils/
│   │   ├── ResourceManager.cs              # Gestión de recursos con lifetimes
│   │   ├── StringBuilderPool.cs            # Object pool para StringBuilder
│   │   ├── MemoryStreamPool.cs             # Object pool para MemoryStream
│   │   └── ApplicationLifecycleManager.cs  # Graceful shutdown
│   ├── Validation/
│   │   ├── GlobalPolicyValidator.cs        # Validación de políticas globales
│   │   └── HierarchicalPolicyResolver.cs   # Resolución jerárquica de políticas
│   ├── Security/
│   │   ├── SecureApiKeyService.cs          # Servicio seguro de API keys
│   │   └── SecurityAuditService.cs         # Auditoría de seguridad
│   └── Diagnostics/
│       ├── DeepDependencyAnalyzer.cs       # Análisis profundo del DI container
│       └── HttpConnectionAnalyzer.cs       # Diagnóstico de conexiones HTTP
│
├── Features/                                # Características del framework
│   ├── Middleware/
│   │   ├── MiddlewarePipeline.cs           # Pipeline de middlewares
│   │   ├── RequestTracingMiddleware.cs     # Rastreo de requests
│   │   ├── ConcurrencyThrottleMiddleware.cs # Control de concurrencia
│   │   ├── CorsValidationMiddleware.cs     # Validación CORS
│   │   ├── ResponseCacheMiddleware.cs      # Caché de respuestas
│   │   ├── CompressionMiddleware.cs        # Compresión gzip/deflate
│   │   ├── LoggingMiddleware.cs            # Logging de requests
│   │   ├── IpFilterMiddleware.cs           # Filtrado por IP
│   │   ├── RateLimitingMiddleware.cs       # Limitación de velocidad
│   │   ├── ApiKeyMiddleware.cs             # Validación de API keys
│   │   └── ServiceProviderMiddleware.cs    # Inyección de servicios en contexto
│   ├── Security/
│   │   ├── InputValidationMiddleware.cs    # Validación de entrada
│   │   ├── ReconnaissanceDetectionMiddleware.cs # Detección de reconocimiento
│   │   ├── ResourceProtectionMiddleware.cs # Protección de recursos
│   │   ├── ServerFingerprintingMiddleware.cs # Anti-fingerprinting
│   │   └── TimingAttackPreventionMiddleware.cs # Prevención timing attacks
│   ├── Routing/
│   │   └── HttpRouter.cs                   # Router principal con soporte de parámetros
│   ├── RequestProcessing/
│   │   ├── LoadBalancedPartitionedRequestProcessor.cs # Procesador con balanceo
│   │   ├── PartitionedRequestProcessor.cs  # Procesador particionado
│   │   └── HttpRequestTask.cs              # Tarea de request
│   ├── Authentication/
│   │   ├── CredentialManagement/
│   │   │   └── CredentialService.cs        # Gestión de JWT, Refresh Tokens, API Keys
│   │   └── TokenGeneration/
│   │       └── JwtTokenGenerator.cs        # Generación y validación de JWT
│   ├── RateLimit/
│   │   ├── RateLimitService.cs             # Servicio de rate limiting
│   │   └── NullRateLimitService.cs         # Implementación nula (cuando deshabilitado)
│   └── Logging/
│       └── PartitionedAsyncLoggerService.cs # Logger particionado de alta concurrencia
│
├── Handlers/                                # Endpoints de la aplicación
│   ├── Development/
│   │   ├── HelloWorldHandlers.cs           # /dev/ping, /dev/echo
│   │   ├── PerformanceTestHandlers.cs      # /dev/perf/*
│   │   ├── DevelopmentToolsHandlers.cs     # /dev/headers, /dev/delay
│   │   └── ResourceIntensiveHandlers.cs    # Tests de CPU/memoria
│   ├── System/
│   │   ├── SystemHealthHandlers.cs         # /health (público)
│   │   ├── AdminSystemHandlers.cs          # /admin/system/* (Admin)
│   │   └── SystemConfigurationHandlers.cs  # /system/configuration (Admin+IP)
│   ├── Authentication/
│   │   └── CredentialManagementHandlers.cs # /auth/login, /auth/refresh, etc.
│   ├── Security/
│   │   └── SecurityDemoHandlers.cs         # /security/demo/*
│   └── Business/
│       ├── UserManagementHandlers.cs       # Gestión de usuarios
│       └── AdminUserManagementHandlers.cs  # Gestión de usuarios (Admin)
│
├── RoslynAnalyzers/                         # Analizadores de código
│   ├── Analyzers/
│   │   └── GlobalPolicyAnalyzer.cs         # Validación de políticas en compilación
│   ├── SourceGenerators/
│   │   └── GlobalPolicyValidationGenerator.cs # Generador de validaciones
│   └── Scripts/
│       └── Advanced-ValidateGlobalPolicies.ps1 # Script de validación MSBuild
│
├── TenantDbProvisioner/                     # Microservicio de aprovisionamiento DB multi-tenant
│   ├── Core/
│   │   ├── TenantDatabaseProvisioner.cs    # Lógica de aprovisionamiento SQL
│   │   ├── TenantDatabaseProvisioningOptions.cs
│   │   └── TenantDatabaseProvisioningModels.cs
│   └── Program.cs                          # Entry point + WebApplicationFactory
│
├── Tests/
│   └── Provisioner.Integration/             # Tests de integración del provisioner
│       ├── TenantDbProvisionerFixture.cs   # Fixture con WebApplicationFactory
│       ├── TenantDatabaseProvisionerTests.cs # Suite de tests
│       └── setup.sql                       # Setup idempotente de SQL
│
└── Program.cs                               # Punto de entrada
```

## FLUJO DE PROCESAMIENTO DE REQUESTS

### Pipeline Completo (Orden de Ejecución)

```
HTTP Request
    ↓
[1] HttpListener.GetContextAsync()
    ↓
[2] HttpConnectionAnalyzer (Diagnóstico inicial)
    ↓
[3] LoadBalancedPartitionedRequestProcessor.EnqueueRequestAsync()
    ↓
    [3a] RequestLoadBalancer.SelectOptimalPartition()
         - Estrategia: Least Busy Worker
         - Circuit Breaker integrado
         - Health checking por partición
    ↓
    [3b] PartitionWorker.TryEnqueueAsync()
         - System.Threading.Channels (lock-free)
         - Bounded channel con capacidad configurable
    ↓
[4] MiddlewarePipeline.ExecuteAsync()
    ↓
    [4.1] InputValidationMiddleware
    [4.2] ReconnaissanceDetectionMiddleware
    [4.3] ResourceProtectionMiddleware
    [4.4] ServerFingerprintingMiddleware
    [4.5] RequestTracingMiddleware (si habilitado)
    [4.6] ConcurrencyThrottleMiddleware
    [4.7] CorsValidationMiddleware
    [4.8] ResponseCacheMiddleware (si habilitado)
    [4.9] CompressionMiddleware (si habilitado)
    [4.10] LoggingMiddleware
    [4.11] IpFilterMiddleware
    [4.12] RateLimitingMiddleware (si habilitado)
    [4.13] ApiKeyMiddleware (si habilitado)
    [4.14] TimingAttackPreventionMiddleware
    [4.15] ServiceProviderMiddleware
    ↓
[5] HttpRouter.TryHandleAsync()
    ↓
    [5.1] CORS Preflight (OPTIONS)
    [5.2] Route Matching (static + parameterized)
    [5.3] Validation JWT/IP (si required)
    [5.4] Handler Execution
    ↓
[6] Handler Method
    ↓
[7] Response Serialization
    ↓
[8] HttpResponse.Close()
```

### Detalles del LoadBalancedPartitionedRequestProcessor

**Arquitectura de Particionamiento**:
```
Request → Load Balancer
              ↓
    ┌─────────┼─────────┐
    ↓         ↓         ↓
Worker-0  Worker-1  Worker-N
    ↓         ↓         ↓
Channel-0 Channel-1 Channel-N (System.Threading.Channels)
    ↓         ↓         ↓
Thread-0  Thread-1  Thread-N (Single Reader per partition)
```

**Características del Load Balancer**:
- **Estrategia 1**: Least Busy (menor profundidad de cola + menor error rate)
- **Estrategia 2**: Round Robin entre workers saludables
- **Estrategia 3**: Emergency Fallback (cualquier worker disponible)
- **Circuit Breaker**: Marca workers como unhealthy si error rate > 25%
- **Auto-recovery**: Reabre circuit si error rate < 10%

**Configuración por Defecto**:
```csharp
BasePartitions = Math.Max(Environment.ProcessorCount, 4)
MaxQueueDepthPerPartition = 1000
RequestTimeout = 30 segundos
FullMode = BoundedChannelFullMode.Wait
SingleReader = true  // Un hilo por partición
SingleWriter = false // Múltiples hilos pueden encolar
```

**Métricas Monitoreadas**:
- Queue depth por partición
- Processed count por partición
- Error count y error rate por partición
- Health status por partición
- Total enqueued/processed/dropped global

## SISTEMA DE MIDDLEWARES

### Interfaz Base
```csharp
public interface IMiddleware
{
    Task InvokeAsync(HttpListenerContext context, Func<Task> next);
}
```

### Patrón de Implementación
```csharp
public class ExampleMiddleware : IMiddleware
{
    public async Task InvokeAsync(HttpListenerContext context, Func<Task> next)
    {
        // Lógica ANTES del siguiente middleware
        await DoSomethingBefore(context);

        // Llamar al siguiente middleware
        await next();

        // Lógica DESPUÉS del siguiente middleware
        await DoSomethingAfter(context);
    }
}
```

### Pipeline Execution
```csharp
// Ejecución recursiva con closure
Func<Task> next = null;
next = async () =>
{
    if (index < _middlewares.Count)
    {
        var middleware = _middlewares[index++];
        await middleware.InvokeAsync(context, next);
    }
};
await next();
```

### Middlewares de Seguridad (Detalle)

**InputValidationMiddleware**:
- Valida tamaño de request (previene DoS)
- Valida headers malformados
- Valida Content-Type
- Previene request smuggling

**ReconnaissanceDetectionMiddleware**:
- Detecta escaneos de puertos/endpoints
- Detecta intentos de directory traversal
- Detecta enumeración de usuarios
- Rate limiting agresivo para IPs sospechosas

**ResourceProtectionMiddleware**:
- Protege endpoints administrativos
- Previene acceso a archivos del sistema
- Bloquea paths peligrosos (.git, .env, etc.)

**ServerFingerprintingMiddleware**:
- Elimina headers reveladores (Server, X-Powered-By)
- Normaliza error responses
- Previene information disclosure

**TimingAttackPreventionMiddleware**:
- Añade delays aleatorios a responses
- Previene timing-based information leaks
- Protege endpoints de autenticación

## SISTEMA DE ROUTING

### HttpRouter

**Registro de Rutas**:
```csharp
// Auto-registro mediante reflection
internal void AutoRegisterRoutes(object instance)
{
    // 1. Validar políticas globales
    GlobalPolicyValidator.ValidateGlobalPolicies(instance);

    // 2. Obtener atributos de clase (GLOBALES)
    var classAuthorizeAttr = type.GetCustomAttribute<AuthorizeAttribute>();
    var classIpRangeAttr = type.GetCustomAttribute<IpRangeAttribute>();
    var classRateLimitAttr = type.GetCustomAttribute<RateLimitAttribute>();

    // 3. Iterar métodos con [RouteConfiguration]
    foreach (var method in methods)
    {
        // 4. Aplicar jerarquía: Clase > Método > Config
        var finalAuthorizeAttr = classAuthorizeAttr ?? method.GetCustomAttribute<AuthorizeAttribute>();
        var finalIpRangeAttr = classIpRangeAttr ?? method.GetCustomAttribute<IpRangeAttribute>();
        var finalRateLimitAttr = classRateLimitAttr ?? method.GetCustomAttribute<RateLimitAttribute>();

        // 5. Registrar ruta
        RegisterRoute(method, path, handler, finalAuthorizeAttr, finalIpRangeAttr, finalRateLimitAttr);
    }
}
```

**Soporte de Rutas Parametrizadas**:
```csharp
// Definición
[RouteConfiguration("/api/users/{id}", HttpMethodType.GET)]
internal async Task GetUser(HttpListenerContext context)
{
    var userId = context.GetRouteParameter("id");
    // ...
}

// Matching
private Dictionary<string, string>? MatchRoutePattern(string pattern, string requestPath)
{
    // Pattern: /api/users/{id}
    // Request: /api/users/123
    // Result: { "id": "123" }

    var patternSegments = pattern.Split('/');
    var requestSegments = requestPath.Split('/');

    if (patternSegments.Length != requestSegments.Length)
        return null;

    var parameters = new Dictionary<string, string>();
    for (int i = 0; i < patternSegments.Length; i++)
    {
        if (patternSegments[i].StartsWith("{") && patternSegments[i].EndsWith("}"))
        {
            var paramName = patternSegments[i].Substring(1, patternSegments[i].Length - 2);
            parameters[paramName] = requestSegments[i];
        }
        else if (patternSegments[i] != requestSegments[i])
        {
            return null;
        }
    }
    return parameters;
}
```

### Almacenamiento de Rutas
```csharp
// Rutas estáticas
ConcurrentDictionary<(HttpMethodType, string), (Handler, AuthorizeAttr, IpRangeAttr)> _routes

// Rutas con parámetros
ConcurrentDictionary<(HttpMethodType, string), (Handler, AuthorizeAttr, IpRangeAttr, Pattern)> _parameterRoutes
```

## SISTEMA DE AUTENTICACIÓN Y AUTORIZACIÓN

### Jerarquía de Políticas (CRÍTICO)

**Precedencia** (de mayor a menor):
1. **Políticas Globales (Clase)** → Aplican a TODOS los métodos
2. **Políticas Específicas (Método)** → Solo si NO hay política global
3. **Configuración Default** → Fallback desde appsettings.json

**Ejemplo de Política Global**:
```csharp
[Authorize(Type = AuthorizationType.JWT, Roles = "Admin")]
[IpRange(new[] { "127.0.0.1", "::1", "192.168.1.0/24" })]
[RateLimit(30, 600)] // 30 requests per 10 minutes
internal class AdminSystemHandlers
{
    // TODOS los métodos heredan automáticamente:
    // - JWT requerido con rol Admin
    // - IP restringida a localhost/red local
    // - Rate limit de 30/10min

    [RouteConfiguration("/admin/system/health", HttpMethodType.GET)]
    internal async Task SystemHealth(HttpListenerContext context) { }

    [RouteConfiguration("/admin/system/gc-collect", HttpMethodType.POST)]
    internal async Task ForceGC(HttpListenerContext context) { }
}
```

**Validación en Tiempo de Compilación**:
```csharp
// GlobalPolicyValidator.cs
public static void ValidateGlobalPolicies(object instance)
{
    var type = instance.GetType();
    var classAttrs = type.GetCustomAttributes<SecurityAttribute>();

    foreach (var method in type.GetMethods())
    {
        var methodAttrs = method.GetCustomAttributes<SecurityAttribute>();

        // ERROR: No se permite duplicación de políticas
        if (classAttrs.Any() && methodAttrs.Any())
        {
            throw new InvalidOperationException(
                $"FAPI001: Handler {type.Name}.{method.Name} has both class-level " +
                $"and method-level security attributes. Use class-level OR method-level, not both.");
        }
    }
}
```

### Tipos de Autenticación

**1. JWT (JSON Web Tokens)**:
```csharp
// Generación
public string GenerateJwtToken(string userId, string[] roles, Dictionary<string, string>? claims = null)
{
    var tokenHandler = new JwtSecurityTokenHandler();
    var key = Encoding.UTF8.GetBytes(_serverConfig.JwtSecretKey);

    var tokenDescriptor = new SecurityTokenDescriptor
    {
        Subject = new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.Name, userId),
            new Claim(ClaimTypes.Role, string.Join(",", roles)),
            // Additional claims
        }),
        Expires = DateTime.UtcNow.AddMinutes(expirationMinutes ?? _credentialConfig.JwtExpirationMinutes),
        SigningCredentials = new SigningCredentials(
            new SymmetricSecurityKey(key),
            SecurityAlgorithms.HmacSha256Signature),
        Issuer = _credentialConfig.JwtIssuer,
        Audience = _credentialConfig.JwtAudience
    };

    return tokenHandler.WriteToken(tokenHandler.CreateToken(tokenDescriptor));
}

// Validación
public ClaimsPrincipal ValidateJwtToken(string token)
{
    var tokenHandler = new JwtSecurityTokenHandler();
    var validationParameters = new TokenValidationParameters
    {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_serverConfig.JwtSecretKey)),
        ValidateIssuer = true,
        ValidIssuer = _credentialConfig.JwtIssuer,
        ValidateAudience = true,
        ValidAudience = _credentialConfig.JwtAudience,
        ClockSkew = TimeSpan.Zero
    };

    return tokenHandler.ValidateToken(token, validationParameters, out _);
}
```

**2. Refresh Tokens**:
```csharp
// Generación
public string GenerateRefreshToken(string userId)
{
    var refreshToken = GenerateSecureToken(); // 64 bytes random

    var tokenData = new RefreshTokenData
    {
        UserId = userId,
        Token = refreshToken,
        CreatedAt = DateTime.UtcNow,
        ExpiresAt = DateTime.UtcNow.AddDays(_options.RefreshTokenExpirationDays),
        IsActive = true
    };

    // Rotación: Si no se permiten múltiples tokens, revocar los existentes
    if (!_options.AllowMultipleRefreshTokens)
    {
        RevokeUserRefreshTokens(userId);
    }

    _refreshTokens[refreshToken] = tokenData;
    return refreshToken;
}

// Refresh (con rotación)
public async Task<(string jwtToken, string refreshToken)?> RefreshTokenAsync(string refreshToken)
{
    // 1. Validar refresh token
    if (!_refreshTokens.TryGetValue(refreshToken, out var tokenData))
        return null;

    if (!tokenData.IsActive || tokenData.ExpiresAt <= DateTime.UtcNow)
        return null;

    // 2. Generar nuevo JWT
    var newJwtToken = GenerateJwtToken(userData.UserId, userData.Roles);

    // 3. Generar nuevo refresh token (rotación)
    var newRefreshToken = GenerateRefreshToken(userData.UserId);

    // 4. Revocar el refresh token usado
    await RevokeRefreshTokenAsync(refreshToken);

    return (newJwtToken, newRefreshToken);
}
```

**3. API Keys**:
```csharp
// Generación
public async Task<string> GenerateApiKeyAsync(string userId, string name, string[] roles)
{
    // Verificar límite
    if (activeKeysCount >= _options.MaxApiKeysPerUser)
        throw new InvalidOperationException("Max API keys reached");

    // Generar key segura
    var apiKey = "fapi_" + Convert.ToBase64String(RandomBytes(32));

    var keyData = new ApiKeyData
    {
        Id = Guid.NewGuid().ToString(),
        UserId = userId,
        Name = name,
        ApiKey = apiKey,
        HashedApiKey = SHA256Hash(apiKey), // Almacenar hash
        Roles = roles,
        CreatedAt = DateTime.UtcNow,
        ExpiresAt = DateTime.UtcNow.AddDays(_options.ApiKeyExpirationDays),
        IsActive = true
    };

    _apiKeys[apiKey] = keyData;
    return apiKey;
}

// Validación
public async Task<ApiKeyInfo?> ValidateApiKeyAsync(string apiKey)
{
    if (!_apiKeys.TryGetValue(apiKey, out var keyData))
        return null;

    if (!keyData.IsActive || (keyData.ExpiresAt.HasValue && keyData.ExpiresAt <= DateTime.UtcNow))
        return null;

    // Actualizar último uso
    keyData.LastUsedAt = DateTime.UtcNow;

    return new ApiKeyInfo { /* ... */ };
}
```

**4. IP Range Validation**:
```csharp
[IpRange(new[] { "127.0.0.1", "::1", "192.168.1.0/24", "10.0.0.1-10.0.0.100" })]
internal class RestrictedHandlers { }

// Validación
public (bool IsAllowed, string Reason) ValidateIpWithDetails(IPAddress clientIp)
{
    foreach (var range in AllowedRanges)
    {
        if (range.Contains("/")) // CIDR notation
        {
            if (IsIpInCidrRange(clientIp, range))
                return (true, $"IP in CIDR range {range}");
        }
        else if (range.Contains("-")) // Range notation
        {
            if (IsIpInRange(clientIp, range))
                return (true, $"IP in range {range}");
        }
        else // Single IP
        {
            if (IPAddress.Parse(range).Equals(clientIp))
                return (true, $"IP matches {range}");
        }
    }

    return (false, "IP not in allowed ranges");
}
```

**5. Development Mode Bypass**:
```csharp
// Solo en modo Development (IsProduction = false)
if (!config.IsProduction)
{
    string body = await ReadRequestBody(context.Request);

    if (body.Contains(config.DevelopmentAuthKeyword)) // "mode_dev"
    {
        var devClaims = new[]
        {
            new Claim(ClaimTypes.Name, "Development User"),
            new Claim(ClaimTypes.Role, "Admin")
        };
        var devIdentity = new ClaimsIdentity(devClaims, "Development");
        context.SetUserPrincipal(new ClaimsPrincipal(devIdentity));
        // Bypass successful
    }
}
```

## SISTEMA DE RATE LIMITING

### Configuración
```csharp
public class RateLimitConfig
{
    public int DefaultRequestLimit { get; set; } = 1000;
    public TimeSpan DefaultTimeWindow { get; set; } = TimeSpan.FromMinutes(1);
    public int BurstLimit { get; set; } = 500;
    public TimeSpan WindowSize { get; set; } = TimeSpan.FromSeconds(10);

    // Reglas específicas por endpoint
    public Dictionary<string, RateLimitRule> EndpointSpecificRules { get; set; }

    // Reglas específicas por cliente
    public Dictionary<string, RateLimitRule> ClientSpecificRules { get; set; }
}
```

### Implementación Lock-Free
```csharp
public class RateLimitService : IRateLimitService
{
    private readonly ConcurrentDictionary<string, ClientRateLimitInfo> _clientRequests = new();

    public bool IsRequestAllowed(string clientId, string endpoint)
    {
        var rule = GetRateLimitRule(clientId, endpoint);
        var nowTicks = DateTime.UtcNow.Ticks;
        var cutoffTicks = nowTicks - rule.TimeWindow.Ticks;

        var clientInfo = _clientRequests.GetOrAdd(clientId, _ => new ClientRateLimitInfo());

        // Limpiar timestamps antiguos (lock-free)
        clientInfo.CleanOldTimestamps(cutoffTicks);

        if (clientInfo.GetCurrentCount() >= rule.RequestLimit)
        {
            return false; // Rate limit exceeded
        }

        clientInfo.AddTimestamp(nowTicks);
        return true;
    }

    private class ClientRateLimitInfo
    {
        private readonly ConcurrentQueue<long> _requestTimestamps = new();
        private readonly AtomicCounter _requestCount = new();

        public void AddTimestamp(long timestampTicks)
        {
            _requestTimestamps.Enqueue(timestampTicks);
            _requestCount.Increment();
        }

        public void CleanOldTimestamps(long cutoffTicks)
        {
            while (_requestTimestamps.TryPeek(out var timestamp) && timestamp < cutoffTicks)
            {
                if (_requestTimestamps.TryDequeue(out _))
                {
                    _requestCount.Decrement();
                }
            }
        }
    }
}
```

### Aplicación de Rate Limits

**A nivel de Clase (Global)**:
```csharp
[RateLimit(100, 300)] // 100 requests per 5 minutes
internal class ApiHandlers { }
```

**A nivel de Método (Específico)**:
```csharp
[RateLimit(10, 60)] // 10 requests per minute
[RouteConfiguration("/api/expensive-operation", HttpMethodType.POST)]
internal async Task ExpensiveOperation(HttpListenerContext context) { }
```

**Precedencia**: Clase > Método > Configuración Default

## SISTEMA DE LOGGING

### PartitionedAsyncLoggerService

**Arquitectura**:
```
Log Message
    ↓
[Round Robin Selector]
    ↓
┌────────┼────────┐
↓        ↓        ↓
Part-0  Part-1  Part-N
↓        ↓        ↓
Channel Channel Channel (Bounded)
↓        ↓        ↓
Writer  Writer  Writer (Background threads)
↓        ↓        ↓
File-0  File-1  File-N
```

**Configuración**:
```csharp
services.AddSingleton<ILoggerService>(provider =>
{
    return new PartitionedAsyncLoggerService(
        config,
        partitionCount: 6,      // 6 partitions para alta concurrencia
        channelCapacity: 1500   // 9,000 mensajes totales (6 * 1500)
    );
});
```

**Características**:
- **Lock-free**: Usa System.Threading.Channels
- **Partitioned**: Múltiples archivos de log para evitar contención
- **Async**: Escritura en background sin bloquear requests
- **Buffered**: Capacidad total = partitionCount × channelCapacity
- **Structured**: Formato consistente con timestamps y niveles

## GESTIÓN DE RECURSOS

### ResourceManager

**Propósito**: Evitar liberación prematura de recursos reutilizables (streams, connections, etc.)

**Lifetimes**:
```csharp
public enum ResourceLifetime
{
    Request,     // Liberar al final del request
    Session,     // Liberar cuando la sesión termine
    Application  // Liberar solo al cerrar la aplicación
}
```

**Uso**:
```csharp
// Registrar recurso
_resourceManager.RegisterResource("HttpListener", _listener, ResourceLifetime.Application);

// Obtener recurso
var listener = _resourceManager.GetResource<HttpListener>("HttpListener");

// Marcar para limpieza (NO libera inmediatamente)
_resourceManager.MarkForCleanup("HttpListener", TimeSpan.FromSeconds(5));

// Limpieza automática cada 30 segundos
private void PerformCleanup(object state)
{
    // Limpiar recursos marcados
    // Limpiar recursos no reutilizables viejos (>10 minutos)
    // Limpiar recursos reutilizables muy viejos (>1 hora sin uso)
}
```

### Object Pools

**StringBuilderPool**:
```csharp
var pool = new StringBuilderPool(maxSize: 50, logger);

// Rent
var sb = pool.Rent();
sb.Append("Hello World");

// Return
pool.Return(sb); // Se limpia automáticamente
```

**MemoryStreamPool**:
```csharp
var pool = new MemoryStreamPool(maxSize: 20, logger);

// Rent
var stream = pool.Rent();
await stream.WriteAsync(data);

// Return
pool.Return(stream); // Se resetea automáticamente
```

**Beneficios**:
- Reduce pressure del GC
- Mejora performance en escenarios de alta concurrencia
- Reduce allocations

## CONFIGURACIÓN (appsettings.json)

### ServerConfig (Principal)
```json
{
  "ServerConfig": {
    "HttpPrefix": "http://localhost:8080/",
    "IsProduction": false,
    "DevelopmentAuthKeyword": "mode_dev",
    "ResponseTimeoutMilliseconds": 30000,
    "MaxConcurrentConnections": 10000,
    "ConnectionTimeoutSeconds": 30,
    "EnableCompression": true,
    "EnableCaching": true,
    "JwtSecretKey": "super_secret_jwt_key_minimum_32_chars",
    "JwtExcludedPaths": ["/dev/ping", "/dev/echo", "/dev/headers"],
    "EnableApiKeys": false,
    "EnableRateLimiting": true,
    "IpWhitelist": ["127.0.0.1", "::1", "192.168.0.0/16", "10.0.0.0/8"],
    "IpBlacklist": [],
    "IpMode": "Mixed",
    "EnableIpValidationLogging": true,
    "LogAllIpAttempts": true,
    "EnableRequestTracing": true,
    "SlowRequestThresholdMs": 2000,
    "TracingExcludedPaths": ["/dev/ping"],
    "EnableDetailedLogging": true,
    "LogSecurityEvents": true,
    "TrackPerformanceMetrics": true,
    "LogPolicyResolution": true,
    "ValidateHandlerPolicyConflicts": true
  }
}
```

### RateLimitConfig
```json
{
  "RateLimitConfig": {
    "DefaultRequestLimit": 1000,
    "DefaultTimeWindow": "00:01:00",
    "BurstLimit": 500,
    "WindowSize": "00:00:10",
    "EndpointSpecificRules": {},
    "ClientSpecificRules": {},
    "GlobalTags": ["handler-first"],
    "IndividualTags": ["attribute-precedence"]
  }
}
```

### CredentialConfig
```json
{
  "CredentialConfig": {
    "JwtExpirationMinutes": 60,
    "JwtIssuer": "FastApi_NetCore",
    "JwtAudience": "FastApi_NetCore",
    "RefreshTokenExpirationDays": 30,
    "AllowMultipleRefreshTokens": false,
    "EnableRefreshTokenRotation": true,
    "ApiKeyExpirationDays": 365,
    "MaxApiKeysPerUser": 10,
    "ApiKeyPrefix": "fapi_",
    "TokenExpirationWarningMinutes": 10,
    "EnableDetailedAuthLogging": true,
    "LoginAttemptsPerMinute": 10,
    "ApiKeyGenerationPerDay": 5,
    "TokenRefreshPerMinute": 5,
    "StorageType": "InMemory",
    "CleanupExpiredTokensDays": 7,
    "AllowedOrigins": ["http://localhost:3000", "http://localhost:8080"],
    "EnableExternalTokenValidation": true,
    "EnableAuthMetrics": true,
    "EnableSecurityAlerts": true
  }
}
```

### ApiKeyConfig
```json
{
  "ApiKeyConfig": {
    "HeaderName": "X-API-Key",
    "RequireApiKey": false,
    "ValidKeys": {
      "demo-key-12345": {
        "Name": "Demo API Key",
        "Roles": ["User"],
        "Enabled": true
      },
      "admin-key-67890": {
        "Name": "Admin Demo Key",
        "Roles": ["Admin"],
        "Enabled": true
      }
    }
  }
}
```

### Partitioning & Load Balancing Config
```json
{
  "PartitioningConfig": {
    "BasePartitions": 0,
    "MinPartitions": 4,
    "MaxQueueDepthPerPartition": 1000,
    "EnableProcessingLogs": false,
    "EnableDetailedMetrics": true,
    "RequestTimeoutSeconds": 30
  },
  "LoadBalancingConfig": {
    "Strategy": "LeastBusy",
    "EnableHealthChecks": true,
    "HealthCheckIntervalSeconds": 10,
    "CircuitBreaker": {
      "ErrorThresholdPercentage": 25,
      "MinimumThroughput": 10,
      "RecoveryTimeSeconds": 30
    }
  },
  "ChannelsConfig": {
    "FullMode": "Wait",
    "SingleReader": true,
    "SingleWriter": false,
    "AllowSynchronousContinuations": false
  },
  "ActivePerformanceProfile": "Development",
  "PerformanceProfiles": {
    "Development": {
      "BasePartitions": 2,
      "MaxQueueDepthPerPartition": 500
    },
    "Production": {
      "BasePartitions": 8,
      "MaxQueueDepthPerPartition": 2000
    },
    "HighLoad": {
      "BasePartitions": 16,
      "MaxQueueDepthPerPartition": 5000
    }
  }
}
```

## ENDPOINTS DISPONIBLES

### Development Endpoints
| Endpoint | Método | Auth | Descripción |
|----------|--------|------|-------------|
| `/dev/ping` | GET | None | Connectivity test |
| `/dev/echo` | POST | None | Echo request body |
| `/dev/headers` | GET | None | Show request headers |
| `/dev/delay/{seconds}` | GET | None | Delayed response |
| `/dev/status/{code}` | GET | None | Custom status code |
| `/dev/perf/fast` | GET | None | Fast response test |
| `/dev/perf/cpu-intensive` | GET | None | CPU intensive operation |

### System Endpoints
| Endpoint | Método | Auth | Rate Limit | Descripción |
|----------|--------|------|------------|-------------|
| `/health` | GET | None | 1000/min | Basic health check |
| `/admin/system/detailed-health` | GET | JWT+Admin | 30/10min | Detailed health check |
| `/admin/system/gc-collect` | POST | JWT+Admin | 30/10min | Force garbage collection |
| `/admin/system/environment` | GET | JWT+Admin | 30/10min | Environment variables |
| `/system/configuration` | GET | JWT+Admin+IP | 10/5min | System configuration |
| `/system/metrics` | GET | JWT+Admin+IP | 10/5min | System metrics |

### Authentication Endpoints
| Endpoint | Método | Auth | Descripción |
|----------|--------|------|-------------|
| `/auth/login` | POST | None | Login with JWT |
| `/auth/refresh` | POST | None | Refresh JWT token |
| `/auth/logout` | POST | JWT | Logout and revoke tokens |
| `/auth/api-keys` | POST | JWT | Generate API key |
| `/auth/api-keys` | GET | JWT | List user API keys |
| `/auth/api-keys/{id}` | DELETE | JWT | Revoke API key |
| `/auth/validate` | POST | None | Validate token |

### Security Demo Endpoints
| Endpoint | Método | Auth | Descripción |
|----------|--------|------|-------------|
| `/security/demo/ip-info` | GET | None | IP information |

## EJEMPLO DE HANDLER COMPLETO

```csharp
/// <summary>
/// Administrative system operations
/// GLOBAL POLICY: JWT + Admin role + Rate limited
/// </summary>
[Authorize(Type = AuthorizationType.JWT, Roles = "Admin")]
[RateLimit(30, 600)] // 30 operations per 10 minutes
internal class AdminSystemHandlers
{
    private readonly ServerConfig _serverConfig;
    private readonly ILoggerService _logger;

    public AdminSystemHandlers(IOptions<ServerConfig> serverConfig, ILoggerService logger)
    {
        _serverConfig = serverConfig.Value;
        _logger = logger;
    }

    [RouteConfiguration("/admin/system/detailed-health", HttpMethodType.GET)]
    internal async Task DetailedHealthCheck(HttpListenerContext context)
    {
        try
        {
            // 1. Obtener servicios del contexto
            var responseHandler = context.GetService<IHttpResponseHandler>();

            // 2. Obtener usuario autenticado
            var principal = context.GetUserPrincipal();
            var userName = principal?.Identity?.Name ?? "Unknown";

            _logger.LogInformation($"[ADMIN] Detailed health check requested by {userName}");

            // 3. Recopilar métricas del sistema
            var process = System.Diagnostics.Process.GetCurrentProcess();
            var healthResponse = new
            {
                Status = "Healthy",
                Service = "FastApi NetCore",
                Version = "1.0.0",
                Timestamp = DateTime.UtcNow,
                Environment = _serverConfig.IsProduction ? "Production" : "Development",
                Uptime = Environment.TickCount64 / 1000,
                SystemMetrics = new
                {
                    ProcessorCount = Environment.ProcessorCount,
                    WorkingSet_MB = process.WorkingSet64 / 1024 / 1024,
                    PrivateMemory_MB = process.PrivateMemorySize64 / 1024 / 1024,
                    TotalProcessorTime = process.TotalProcessorTime.TotalSeconds,
                    ThreadCount = process.Threads.Count,
                    HandleCount = process.HandleCount
                },
                Configuration = new
                {
                    MaxConcurrentConnections = _serverConfig.MaxConcurrentConnections,
                    RateLimitingEnabled = _serverConfig.EnableRateLimiting,
                    CompressionEnabled = _serverConfig.EnableCompression,
                    CachingEnabled = _serverConfig.EnableCaching,
                    RequestTracingEnabled = _serverConfig.EnableRequestTracing
                },
                Security = new
                {
                    PolicyApplied = "JWT + Admin role (GLOBAL policy)",
                    RateLimit = "30 operations per 10 minutes (GLOBAL policy)",
                    AccessLevel = "System Administrators Only",
                    RequestedBy = userName
                }
            };

            // 4. Enviar respuesta
            await responseHandler.SendAsync(context, healthResponse, true);
        }
        catch (Exception ex)
        {
            _logger.LogError($"[ADMIN] Error in detailed health check: {ex}");
            await ErrorHandler.SendErrorResponse(context, HttpStatusCode.InternalServerError,
                "Error retrieving health information");
        }
    }

    [RouteConfiguration("/admin/system/gc-collect", HttpMethodType.POST)]
    internal async Task ForceGarbageCollection(HttpListenerContext context)
    {
        try
        {
            var responseHandler = context.GetService<IHttpResponseHandler>();
            var principal = context.GetUserPrincipal();
            var userName = principal?.Identity?.Name ?? "Unknown";

            _logger.LogWarning($"[ADMIN] Forced GC requested by {userName}");

            var sw = System.Diagnostics.Stopwatch.StartNew();
            var beforeGC = GC.GetTotalMemory(false) / 1024 / 1024;

            GC.Collect(2, GCCollectionMode.Forced, blocking: true, compacting: true);
            GC.WaitForPendingFinalizers();
            GC.Collect(2, GCCollectionMode.Forced, blocking: true, compacting: true);

            sw.Stop();
            var afterGC = GC.GetTotalMemory(false) / 1024 / 1024;

            var response = new
            {
                Message = "🗑️ Garbage Collection Forced (Admin Operation)",
                Operation = new
                {
                    Action = "FORCE_GC",
                    Status = "COMPLETED",
                    ExecutionTimeMs = sw.ElapsedMilliseconds,
                    Timestamp = DateTime.UtcNow
                },
                MemoryStats = new
                {
                    BeforeGC_MB = beforeGC,
                    AfterGC_MB = afterGC,
                    FreedMemory_MB = beforeGC - afterGC
                },
                Security = new
                {
                    AuthRequired = "JWT + Admin Role (GLOBAL policy)",
                    RateLimit = "30 operations per 10 minutes (GLOBAL policy)",
                    ExecutedBy = userName
                }
            };

            await responseHandler.SendAsync(context, response, true);
        }
        catch (Exception ex)
        {
            _logger.LogError($"[ADMIN] Error forcing GC: {ex}");
            await ErrorHandler.SendErrorResponse(context, HttpStatusCode.InternalServerError,
                "Error forcing garbage collection");
        }
    }
}
```

## ROSLYN ANALYZERS

### GlobalPolicyAnalyzer

**Propósito**: Validar políticas de seguridad en tiempo de compilación

**Reglas Implementadas**:
- **FAPI001**: No permitir duplicación de políticas (clase + método)
- **FAPI002**: Validar que políticas globales se apliquen correctamente
- **FAPI003**: Detectar conflictos de configuración
- **FAPI004**: Validar que handlers internos usen `internal` modifier

**Ejecución**:
```xml
<!-- En FastApi NetCore.csproj -->
<Target Name="ValidateGlobalPolicies" BeforeTargets="Build">
    <Message Text="🔍 Running Advanced Global Policy Validation..." Importance="high" />
    <Exec Command="powershell.exe -ExecutionPolicy Bypass -File &quot;RoslynAnalyzers\Scripts\Advanced-ValidateGlobalPolicies.ps1&quot;"
          ContinueOnError="false" />
</Target>
```

**Script de Validación** (Advanced-ValidateGlobalPolicies.ps1):
```powershell
# Analizar todos los handlers
$handlerFiles = Get-ChildItem -Path "Handlers" -Filter "*.cs" -Recurse

foreach ($file in $handlerFiles) {
    $content = Get-Content $file.FullName -Raw

    # Validar políticas globales
    if ($content -match '\[Authorize.*\][\s\S]*?class\s+(\w+)') {
        $className = $Matches[1]

        # Verificar que no haya políticas en métodos
        if ($content -match 'class\s+' + $className + '[\s\S]*?\[Authorize.*\][\s\S]*?internal\s+async\s+Task') {
            Write-Error "FAPI001: Class $className has both class-level and method-level [Authorize]"
            exit 1
        }
    }
}

Write-Host "✅ SUCCESS: All global policy rules are followed correctly!"
```

## PATRONES DE DISEÑO IMPLEMENTADOS

### 1. Middleware Pattern
```csharp
// Pipeline de procesamiento encadenado
MiddlewarePipeline
    .Use(new Middleware1())
    .Use(new Middleware2())
    .Use(new Middleware3())
    .ExecuteAsync(context);
```

### 2. Dependency Injection
```csharp
// Inversión de control con Microsoft.Extensions.DependencyInjection
services.AddSingleton<IHttpRouter, HttpRouter>();
services.AddSingleton<ILoggerService, PartitionedAsyncLoggerService>();
```

### 3. Circuit Breaker
```csharp
// En LoadBalancedPartitionedRequestProcessor
var errorRate = ProcessedCount > 0 ? (ErrorCount * 100.0 / ProcessedCount) : 0;
if (ErrorCount > 10 && errorRate > 25)
{
    _isHealthy = false; // Circuit OPEN

    // Auto-recovery después de 30 segundos
    _ = Task.Delay(TimeSpan.FromSeconds(30)).ContinueWith(_ =>
    {
        _isHealthy = true; // Circuit HALF-OPEN
    });
}
```

### 4. Object Pool
```csharp
// Reducir GC pressure con pooling
var sb = _stringBuilderPool.Rent();
try
{
    sb.Append("Data");
    return sb.ToString();
}
finally
{
    _stringBuilderPool.Return(sb);
}
```

### 5. Factory Pattern
```csharp
// HttpServerFactory para crear instancias de HttpListener
public interface IHttpServerProvider
{
    HttpListener CreateListener();
}
```

### 6. Strategy Pattern
```csharp
// Load balancing strategies
public enum LoadBalancingStrategy
{
    LeastBusy,
    RoundRobin,
    Random,
    WeightedRoundRobin
}
```

### 7. Observer Pattern
```csharp
// Event bus para comunicación entre componentes
public interface IEventBus
{
    void Publish<T>(T eventData) where T : IEvent;
    void Subscribe<T>(Action<T> handler) where T : IEvent;
}
```

### 8. Template Method
```csharp
// BaseApiHandler con métodos plantilla
public abstract class BaseApiHandler
{
    protected abstract Task<object> ExecuteAsync(HttpListenerContext context);

    public async Task HandleAsync(HttpListenerContext context)
    {
        await PreExecute(context);
        var result = await ExecuteAsync(context);
        await PostExecute(context, result);
    }
}
```

### 9. Builder Pattern
```csharp
// MiddlewarePipeline construction
var pipeline = new MiddlewarePipeline();
pipeline.Use(new LoggingMiddleware())
        .Use(new AuthenticationMiddleware())
        .Use(new AuthorizationMiddleware());
```

### 10. Repository Pattern
```csharp
// CredentialService actúa como repository
public interface ICredentialService
{
    Task<string> GenerateApiKeyAsync(string userId, string name, string[] roles);
    Task<ApiKeyInfo?> ValidateApiKeyAsync(string apiKey);
    Task<IEnumerable<ApiKeyInfo>> GetUserApiKeysAsync(string userId);
}
```

## OPTIMIZACIONES DE PERFORMANCE

### 1. Lock-Free Concurrency
```csharp
// ConcurrentDictionary para routing
ConcurrentDictionary<(HttpMethodType, string), RouteInfo> _routes

// ConcurrentQueue para rate limiting
ConcurrentQueue<long> _requestTimestamps

// Atomic counters
Interlocked.Increment(ref _totalEnqueued)
```

### 2. Channel-Based Processing
```csharp
// System.Threading.Channels para comunicación asíncrona
var channelOptions = new BoundedChannelOptions(capacity)
{
    FullMode = BoundedChannelFullMode.Wait,
    SingleReader = true,  // Evita contención
    SingleWriter = false
};
var channel = Channel.CreateBounded<HttpRequestTask>(channelOptions);
```

### 3. Object Pooling
```csharp
// StringBuilder pool
StringBuilderPool(maxSize: 50)

// MemoryStream pool
MemoryStreamPool(maxSize: 20)

// Reduce allocations y GC pressure
```

### 4. Partitioned Logging
```csharp
// Múltiples archivos de log para evitar contención
PartitionedAsyncLoggerService(partitionCount: 6, channelCapacity: 1500)

// Round-robin selection
var partitionIndex = Interlocked.Increment(ref _roundRobinCounter) % _partitionCount;
```

### 5. Request Partitioning
```csharp
// Divide workload en particiones aisladas
LoadBalancedPartitionedRequestProcessor(
    BasePartitions: Environment.ProcessorCount,
    MaxQueueDepthPerPartition: 1000
)

// Cada partición tiene su propio thread y channel
```

### 6. Compression
```csharp
// Compresión gzip/deflate de responses
if (context.Request.Headers["Accept-Encoding"]?.Contains("gzip") == true)
{
    using var gzipStream = new GZipStream(outputStream, CompressionMode.Compress);
    await gzipStream.WriteAsync(data);
    context.Response.Headers["Content-Encoding"] = "gzip";
}
```

### 7. Response Caching
```csharp
// Cache de responses HTTP
if (_cache.TryGetValue(cacheKey, out var cachedResponse))
{
    context.Response.StatusCode = cachedResponse.StatusCode;
    context.Response.ContentType = cachedResponse.ContentType;
    await context.Response.OutputStream.WriteAsync(cachedResponse.Body);
    return;
}
```

### 8. Async/Await Throughout
```csharp
// Todo el pipeline es asíncrono
public async Task InvokeAsync(HttpListenerContext context, Func<Task> next)
{
    await DoWork();
    await next();
}
```

## MÉTRICAS Y OBSERVABILIDAD

### Logging Levels
- **Debug**: Información detallada para debugging
- **Information**: Eventos normales del sistema
- **Warning**: Situaciones anómalas pero no errores
- **Error**: Errores que requieren atención

### Structured Logging Format
```
[LEVEL] YYYY-MM-DD HH:MM:SS - [COMPONENT] Message
[INFO] 2025-01-16 14:30:45 - [HTTP] Server started successfully
[INFO] 2025-01-16 14:30:50 - [ROUTER] Request started: GET /health
[INFO] 2025-01-16 14:30:50 - [POLICY-RESOLUTION] SystemHealthHandlers.HealthCheck -> /health
[INFO] 2025-01-16 14:30:50 - Request completed: GET /health - Status: 200 - Duration: 2ms
```

### Performance Metrics Tracked
- **Request latency** (p50, p95, p99)
- **Throughput** (requests/second)
- **Queue depth** por partición
- **Error rate** por partición y global
- **Circuit breaker state** (OPEN/HALF-OPEN/CLOSED)
- **Memory usage** (working set, private memory)
- **Thread count**
- **Handle count**
- **GC collections** (Gen 0, 1, 2)

### Health Check Response
```json
{
  "Status": "Healthy",
  "Service": "FastApi NetCore",
  "Version": "1.0.0",
  "Timestamp": "2025-01-16T14:30:50Z",
  "Environment": "Development",
  "Uptime": 3600,
  "SystemMetrics": {
    "ProcessorCount": 8,
    "WorkingSet_MB": 120,
    "PrivateMemory_MB": 80,
    "TotalProcessorTime": 45.5,
    "ThreadCount": 32,
    "HandleCount": 450
  }
}
```

## EXTENSIBILIDAD

### Agregar Nuevo Middleware
```csharp
// 1. Implementar IMiddleware
public class CustomMiddleware : IMiddleware
{
    public async Task InvokeAsync(HttpListenerContext context, Func<Task> next)
    {
        // Lógica antes
        await next();
        // Lógica después
    }
}

// 2. Registrar en el pipeline (HttpService.cs)
_middlewarePipeline.Use(new CustomMiddleware());
```

### Agregar Nuevo Endpoint
```csharp
// 1. Crear handler class
[RateLimit(100, 60)]
internal class MyCustomHandlers
{
    [RouteConfiguration("/api/custom", HttpMethodType.GET)]
    internal async Task CustomEndpoint(HttpListenerContext context)
    {
        var responseHandler = context.GetService<IHttpResponseHandler>();
        await responseHandler.SendAsync(context, new { Message = "Custom" }, true);
    }
}

// 2. Auto-registro en Program.cs
services.AddRouteHandlers(); // Reflection-based registration
```

### Agregar Nuevo Servicio
```csharp
// 1. Definir interfaz
public interface IMyService
{
    Task DoSomethingAsync();
}

// 2. Implementar servicio
public class MyService : IMyService
{
    public async Task DoSomethingAsync() { }
}

// 3. Registrar en DI (Program.cs)
services.AddSingleton<IMyService, MyService>();
```

## LIMITACIONES Y ADVERTENCIAS

### NO es para Producción
- HttpListener es menos eficiente que Kestrel
- Seguridad educativa, no enterprise-grade
- Sin soporte de WebSockets
- Sin soporte de gRPC
- Sin soporte de HTTP/2, HTTP/3
- Sin integración con ORMs (Entity Framework, Dapper)

### Almacenamiento In-Memory
- JWT refresh tokens en memoria (se pierden al reiniciar)
- API keys en memoria (se pierden al reiniciar)
- Cache en memoria (se pierde al reiniciar)
- Rate limiting en memoria (se resetea al reiniciar)

### Recomendaciones para Producción
- **ASP.NET Core Web API** - Framework oficial de Microsoft
- **FastAPI** (Python) - Alta performance con async
- **Express.js** (Node.js) - Ecosistema maduro
- **Spring Boot** (Java) - Enterprise-ready

## CASOS DE USO EDUCATIVOS

### 1. Aprender Arquitectura de Frameworks Web
- Entender cómo funciona un framework internamente
- Ver implementación de middleware pipeline
- Estudiar routing y request processing

### 2. Aprender Patrones de Diseño
- Ver 10+ patrones implementados en un proyecto real
- Estudiar aplicaciones prácticas de cada patrón

### 3. Aprender Concurrencia y Performance
- Channels y lock-free programming
- Partitioning y load balancing
- Circuit breakers y resilience patterns

### 4. Aprender Seguridad Web
- Implementación de JWT
- Rate limiting strategies
- IP filtering y validation
- Timing attack prevention

### 5. Aprender Dependency Injection
- Configuración avanzada de DI
- Service lifetimes (Singleton, Scoped, Transient)
- Service location pattern

## FLUJO DE INICIO DE LA APLICACIÓN

```
Program.Main()
    ↓
[1] ConfigurationManager.ConfigureServices()
    → Cargar appsettings.json
    → Registrar ServerConfig, RateLimitConfig, etc.
    → Registrar PartitionedAsyncLoggerService
    ↓
[2] Registrar servicios en DI Container
    → IHttpResponseHandler
    → IApiKeyService
    → IRateLimitService
    → JwtTokenGenerator
    → CredentialService
    → LoadBalancedPartitionedRequestProcessor
    → HttpRouter
    → Middlewares (17 middlewares)
    → Handlers (auto-registro via reflection)
    ↓
[3] Host.CreateDefaultBuilder().Build()
    ↓
[4] ApplicationLifecycleManager
    → Registrar recursos para graceful shutdown
    ↓
[5] DeepDependencyAnalyzer.AnalyzeAllDependenciesAsync()
    → Análisis profundo del DI container
    ↓
[6] HttpTunnelService.StartAsync()
    ↓
    [6.1] HttpListener.Start()
    [6.2] Configurar MiddlewarePipeline (17 middlewares en orden)
    [6.3] Iniciar accept loop
    ↓
[7] Accept Loop (while !cancelled)
    ↓
    [7.1] HttpListener.GetContextAsync()
    [7.2] HttpConnectionAnalyzer.AnalyzeHttpContextAsync()
    [7.3] LoadBalancedPartitionedRequestProcessor.EnqueueRequestAsync()
    [7.4] MiddlewarePipeline.ExecuteAsync()
    [7.5] HttpRouter.TryHandleAsync()
    [7.6] Handler execution
    [7.7] Response.Close()
    ↓
[Loop continues until cancellation]
    ↓
[8] Graceful Shutdown
    ↓
    [8.1] Cancel accept loop
    [8.2] Stop HttpListener
    [8.3] Dispose LoadBalancedPartitionedRequestProcessor
    [8.4] Dispose MiddlewarePipeline
    [8.5] Dispose ResourceManager
    [8.6] Dispose StringBuilderPool, MemoryStreamPool
    [8.7] Dispose ApplicationLifecycleManager
```

## COMANDOS ÚTILES

### Compilar y Ejecutar
```bash
# Compilar
dotnet build

# Ejecutar
dotnet run

# Ejecutar en modo Release
dotnet run --configuration Release
```

### Testing con cURL
```bash
# Health check
curl http://localhost:8080/health

# Login (obtener JWT)
curl -X POST http://localhost:8080/auth/login \
  -H "Content-Type: application/json" \
  -d '{"username":"admin","password":"admin123"}'

# Endpoint protegido con JWT
curl http://localhost:8080/admin/system/detailed-health \
  -H "Authorization: Bearer YOUR_JWT_TOKEN"

# Development mode bypass
curl -X POST http://localhost:8080/admin/system/gc-collect \
  -H "Content-Type: application/json" \
  -d '{"mode_dev":true}'
```

### Variables de Entorno
```bash
# Windows
set ServerConfig__IsProduction=true
dotnet run

# Linux/Mac
export ServerConfig__IsProduction=true
dotnet run
```

## RESUMEN EJECUTIVO

FastApi-NetCore es un **framework web experimental** construido sobre .NET 8 que implementa su propia infraestructura HTTP usando `HttpListener` en lugar de ASP.NET Core. Con ~20,610 líneas de código, demuestra:

- ✅ **Arquitectura avanzada** con pipeline de 17 middlewares
- ✅ **Alta concurrencia** mediante partitioning, channels y load balancing
- ✅ **Seguridad multinivel** con JWT, API Keys, IP filtering y rate limiting
- ✅ **10+ patrones de diseño** implementados (Middleware, Circuit Breaker, Object Pool, etc.)
- ✅ **Lock-free programming** con ConcurrentDictionary, Channels y Atomic operations
- ✅ **Observabilidad completa** con logging particionado y métricas detalladas
- ✅ **Roslyn Analyzers** para validación en tiempo de compilación
- ✅ **Resource management** avanzado con pools y lifecycle management

Es un **excelente proyecto educativo** para aprender cómo funcionan los frameworks web modernos internamente, pero **NO está diseñado para producción**. Para aplicaciones reales, se recomienda usar ASP.NET Core, FastAPI, Express.js o Spring Boot.

---

**Fecha de análisis**: 2025-01-16
**Versión analizada**: 1.0.0
**Branch**: claude/project-analysis-01ENX8DgMiorzx2WdxL34N77
**Último commit**: e042035 - "mejoras en el channels, particionado y balanceo de peticiones"
