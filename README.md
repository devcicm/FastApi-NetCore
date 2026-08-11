# FastApi NetCore Framework

**FastApi NetCore** es un framework de aplicaciones web de alto rendimiento construido sobre .NET 8, diseñado para crear APIs HTTP rápidas, seguras y escalables con facilidad y flexibilidad. Implementado sobre `HttpListener` con arquitectura modular, multi-tenant, panel de administración CPanel y soporte para WebSocket/SSE.

[![.NET 8](https://img.shields.io/badge/.NET-8.0-purple.svg)](https://dotnet.microsoft.com/)
[![License](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE.txt)
[![Build Status](https://img.shields.io/badge/build-passing-brightgreen.svg)](#)
[![Version](https://img.shields.io/badge/version-1.0.0-orange.svg)](#)

## 🌟 Características Principales

### 🚀 Alto Rendimiento
- **HttpListener optimizado** con pooling de conexiones y manejo asíncrono
- **Sistema de logging particionado** para máximo throughput
- **Memory-mapped data management** para operaciones de datos eficientes
- **Pooling de objetos** para reducir la presión del garbage collector
- **Rate limiting inteligente** por IP y por endpoint
- **3 motores HTTP intercambiables**: HttpListener, HttpSys (kernel), IOCP
- **Hardware Performance Profiles** auto-detectados (Tiny, Standard, Performance, Production, Hyperscale)

### 🔐 Seguridad Avanzada
- **Autenticación JWT** con rotación automática de tokens
- **Autorización basada en roles** con políticas jerárquicas
- **Rate limiting por IP y endpoint** con protección anti-DDoS
- **API Key management** con scopes y expiración
- **Validación de IP** con rangos personalizables
- **WAF (Web Application Firewall)** integrado en CPanel
- **Middleware de seguridad** con detección de ataques

### 📊 Observabilidad Completa
- **Distributed tracing** con TraceId/CorrelationId
- **Health checks** avanzados con métricas detalladas
- **Logging estructurado** con rotación por categoría (Security, Audit, Performance, Errors)
- **Performance monitoring** en tiempo real con TrafficMetricsService
- **Request tracing** completo con correlación de IDs
- **Circuit Breaker** y métricas de resiliencia

### ⚙️ Arquitectura Modular
- **Dependency injection** integrado
- **Middleware pipeline** personalizable
- **Handler-based routing** con atributos declarativos
- **Multi-tenant** con estrategias de identificación (API Key, Header, Subdomain)
- **Particionamiento de requests** con prioridad (High/Normal/Low)
- **Load balancing** entre workers con selección inteligente
- **Canales asíncronos** (System.Threading.Channels) con backpressure
- **CPanel de administración** con eventos real-time (Console, SSE, Webhook, Email)
- **Plugin architecture** para extensibilidad
- **Roslyn Analyzers** para validación de políticas en compile-time

## 📋 Índice

* [🎯 Descripción General](#-descripción-general)
* [✨ Propósito y Beneficios](#-propósito-y-beneficios)
* [🏗️ Arquitectura del Sistema](#️-arquitectura-del-sistema)
* [🔐 Jerarquía de Autenticación](#-jerarquía-de-autenticación)
* [⚙️ Configuración y Despliegue](#️-configuración-y-despliegue)
* [🛡️ Políticas de Seguridad](#️-políticas-de-seguridad)
* [🎛️ CPanel de Administración](#️-cpanel-de-administración)
* [📡 Testing con Postman](#-testing-con-postman)
* [🧪 Testing con Playwright/Stress](#-testing-con-playwrightstress)
* [🔬 Ejemplos de Endpoints](#-ejemplos-de-endpoints)
* [🚦 Rate Limiting y Performance](#-rate-limiting-y-performance)
* [📊 Monitoreo y Observabilidad](#-monitoreo-y-observabilidad)
* [🎨 Diagramas de Arquitectura](#-diagramas-de-arquitectura)

## 🎯 Descripción General

**FastApi NetCore** es un framework HTTP de producción sobre .NET 8 construido con `HttpListener` y arquitectura modular. Diseñado para crear APIs escalables con multi-tenancy, panel de administración CPanel, balanceo de carga, particionamiento por prioridad, streaming WebSocket/SSE, y validación estática de políticas con Roslyn Analyzers. Combina carácter educativo (código claro y documentado) con calidad de producción (circuit breakers, resiliencia, métricas, stress tests).

### 🔧 Capacidades de Producción

- 🛡️ **Seguridad Completa**: JWT con refresh tokens, API Keys con scopes, WAF, validación IP con CIDR, validación de políticas jerárquicas
- ⚡ **Alto Rendimiento**: 3 motores HTTP intercambiables (HttpListener, HttpSys, IOCP), 5 hardware profiles auto-detectados, pooling, particionamiento por prioridad
- 🔍 **Observabilidad Avanzada**: Logging estructurado por categoría, distributed tracing, métricas en tiempo real, circuit breaker, health checks
- 🚦 **Rate Limiting Inteligente**: Sliding window por IP/endpoint, burst control, perfiles por cliente, herencia de políticas
- 🌐 **Multi-Tenant**: Estrategias por API Key, Header, Subdominio; configuración aislada por tenant; **[TenantDbProvisioner](TenantDbProvisioner/)** para aprovisionamiento de DBs por tenant
- 🎛️ **CPanel de Administración**: WAF, eventos real-time (Console/SSE/Webhook/Email), gestión de WAF, tenants, contratos, status
- 📊 **Validación Estática**: Roslyn Analyzers (FAPI001-FAPI041) validan políticas en compile-time
- 🧪 **Testing Completo**: StressTestClient (10K+ RPS), Playwright E2E, validación de scripts PowerShell

---

## ✨ Propósito y Beneficios

### 🏢 **Para Producción**
- **🚀 Performance**: Pooling, partitioning, circuit breakers, multi-motor engine
- **🔐 Seguridad**: JWT + API Keys + WAF + IP filtering con validación compile-time
- **📈 Escalabilidad**: Multi-tenant, load balancing, canales asíncronos con backpressure
- **🛡️ Resiliencia**: Circuit breaker, graceful shutdown, distributed tracing
- **🔧 Mantenibilidad**: Roslyn Analyzers detectan errores en compile-time, no en runtime

### 📚 **Para Aprendizaje**
- **📖 Comprensión de Frameworks**: Implementación clara de HttpListener, middleware pipeline, DI
- **🔧 Patrones de Diseño**: Middleware, policy inheritance, async/await, channel-based concurrency
- **🛡️ Conceptos Avanzados**: JWT, rate limiting, WebSocket/SSE, multi-tenancy, WAF
- **⚡ Performance Engineering**: Pooling, partitioning, hardware profiles, métricas

### 🎯 **Casos de Uso**
- **🔧 Microservicios**: API HTTP liviana con bajo footprint de memoria
- **🏢 SaaS Multi-Tenant**: Aislamiento de tenants con configuración independiente
- **📡 Real-Time APIs**: WebSocket/SSE para dashboards y notificaciones
- **🛡️ WAF-Protected Endpoints**: Validación de seguridad en capa de aplicación
- **📚 Educación**: Framework para enseñar arquitectura de servidores web

---

## 🏗️ Arquitectura del Sistema

```mermaid
graph TB
    A[HTTP Request] --> B[Request Tracing]
    B --> C[Concurrency Throttle] 
    C --> D[CORS Validation]
    D --> E[Response Cache]
    E --> F[Compression]
    F --> G[Logging Middleware]
    G --> H[IP Filter]
    H --> I[Rate Limiting]
    I --> J[API Key Validation]
    J --> K[JWT Authentication]
    K --> L[Authorization]
    L --> M[Service Provider]
    M --> N[Router & Handlers]
    N --> O[HTTP Response]
```

### 🔧 **Componentes del Sistema**

| Componente | Responsabilidad | Configuración |
|------------|----------------|---------------|
| **🛡️ Security Pipeline** | Autenticación y autorización multicapa | `ServerConfig.EnableApiKeys`, `JwtSecretKey` |
| **📊 Observability Layer** | Logging, métricas y tracing | `EnableDetailedLogging`, `TrackPerformanceMetrics` |
| **⚡ Performance Layer** | Rate limiting, compresión, caché | `EnableRateLimiting`, `EnableCompression` |
| **🔧 Configuration Manager** | Gestión de configuración multi-entorno | `appsettings.json`, variables de entorno |

---

## 🎨 Diagramas de Arquitectura

### Diagrama 1: Pipeline de Middleware
```mermaid
graph LR
    A[HTTP Request] --> B[Request Tracing]
    B --> C[Concurrency Throttle]
    C --> D[CORS Validation]
    D --> E[Response Cache]
    E --> F[Compression]
    F --> G[Logging Middleware]
    G --> H[IP Filter]
    H --> I[Rate Limiting]
    I --> J[API Key Validation]
    J --> K[JWT Authentication]
    K --> L[Authorization]
    L --> M[Service Provider]
    M --> N[Router & Handlers]
    N --> O[HTTP Response]
```

### Diagrama 2: Ciclo de Vida de una Request HTTP
```mermaid
sequenceDiagram
    participant C as Client
    participant S as HttpListener
    participant M as Middleware Pipeline
    participant R as HttpRouter
    participant H as Handler
    participant P as Policy Validator

    C->>S: HTTP Request
    S->>M: Process Request
    M->>P: Validate Policies
    P->>R: Route to Handler
    R->>H: Invoke Handler
    H->>M: Response
    M->>S: Processed Response
    S->>C: HTTP Response
```

### Diagrama 3: Herencia de Políticas Globales
```mermaid
graph TB
    subgraph "AdminSystemHandlers (Global Policy)"
        A1[Authorize JWT + Admin]
        A2[RateLimit 30/10min]
    end

    subgraph "Métodos Heredados"
        M1["GetHealth() - hereda A1, A2"]
        M2["GetConfig() - hereda A1, A2"]
        M3["ForceGC() - hereda A1, A2"]
    end

    A1 --> M1
    A1 --> M2
    A1 --> M3
    A2 --> M1
    A2 --> M2
    A2 --> M3
```

### Diagrama 4: Descubrimiento de Handlers por Reflección
```mermaid
graph TD
    A[App Start] --> B[Scan Assemblies]
    B --> C{Find Types with RouteConfiguration}
    C --> D[Filter: Inherits BaseStreamingHandler?]
    D -->|Yes| E[Register Streaming Route]
    D -->|No| F[Register HTTP Route]
    E --> G[Build Route Table]
    F --> G
    G --> H[HttpRouter Ready]
```

### Diagrama 5: Flujo de Autenticación JWT
```mermaid
sequenceDiagram
    participant C as Client
    participant M as Middleware
    participant J as JwtService
    participant H as Handler

    C->>M: Request + Bearer Token
    M->>J: Validate Token
    J->>J: Check Signature & Expiry
    alt Token Valid
        J-->>M: ClaimsPrincipal
        M->>H: Invoke with User Context
        H-->>M: Response
    else Token Invalid
        J-->>M: 401 Unauthorized
        M-->>C: 401 Response
    end
```

### Diagrama 6: Rate Limiting con Sliding Window
```mermaid
graph LR
    A[Request] --> B{Rate Limit Check}
    B -->|Under Limit| C[Allow]
    B -->|Over Limit| D[429 Too Many Requests]
    C --> E[Process Request]
    E --> F[Update Counter]
    F --> G[(Sliding Window)]
```

---

## 🔐 Jerarquía de Autenticación

### 📋 **Precedencia de Políticas (en orden)**

1. **🏛️ Políticas Globales (Clase)**: Se aplican a TODOS los métodos del controlador
2. **🎯 Políticas Específicas (Método)**: Solo cuando no hay política global
3. **⚙️ Configuración por Defecto**: Fallback desde `appsettings.json`

### 🛡️ **Tipos de Autenticación Soportados**

#### **1. JWT Authentication**
```csharp
[Authorize(Type = AuthorizationType.JWT, Roles = "Admin,Manager")]
internal async Task SecureEndpoint(HttpListenerContext context)
{
    // Solo usuarios con roles Admin o Manager pueden acceder
}
```

#### **2. IP Range Validation**  
```csharp
[IpRange(new[] { "192.168.1.0/24", "10.0.0.1-10.0.0.100" })]
internal async Task InternalEndpoint(HttpListenerContext context)
{
    // Solo IPs de redes internas pueden acceder
}
```

#### **3. API Key Validation**
```csharp
// Configurado globalmente en ServerConfig.EnableApiKeys = true
// Valida header X-API-Key automáticamente
```

#### **4. Development Mode Bypass**
```csharp
// En modo Development, enviar JSON con keyword configurable:
// {"mode_dev": true, "data": "..."}
// Solo funciona cuando IsProduction = false
```

## ⚙️ Configuración y Despliegue

### 🚀 **Inicio Rápido**

1. **Clona el repositorio**:
```bash
git clone https://github.com/devcicm/FastApi-NetCore.git
cd FastApi-NetCore
```

2. **Compila y ejecuta**:
```bash
dotnet build
dotnet run
```

3. **Servidor iniciado**: `http://localhost:8080`

### 📁 **Estructura de Configuración**

```
📦 FastApi NetCore/
├── 📄 appsettings.json     # Configuración única centralizada
└── 🔧 Variables de entorno # Override dinámico para producción
```

> **⚠️ Nota**: El proyecto usa **únicamente** `appsettings.json` para evitar conflictos de configuración. Los perfiles múltiples fueron removidos para simplificar el despliegue.

### ⚙️ **Configuración Completa Explicada**

#### **🌐 ServerConfig - Configuración del Servidor**

```json
{
  "ServerConfig": {
    // 🔧 === CONFIGURACIÓN BÁSICA DEL SERVIDOR ===
    "HttpPrefix": "http://localhost:8080/",
    // ↳ URL base donde escucha el servidor HTTP. DEBE terminar con '/'
    
    "IsProduction": false,
    // ↳ Modo de operación: false=Development, true=Production
    //   En Development: permite bypass de autenticación con keywords
    //   En Production: aplica todas las validaciones de seguridad
    
    "DevelopmentAuthKeyword": "mode_dev",
    // ↳ Palabra clave para bypass de autenticación en modo Development
    //   Enviar {"mode_dev": true} en el body para saltar JWT
    
    // ⚡ === CONFIGURACIÓN DE RENDIMIENTO ===
    "ResponseTimeoutMilliseconds": 30000,
    // ↳ Timeout máximo para respuestas HTTP (30 segundos)
    
    "MaxConcurrentConnections": 10000,
    // ↳ Número máximo de conexiones simultáneas permitidas
    
    "ConnectionTimeoutSeconds": 30,
    // ↳ Timeout para establecer nuevas conexiones
    
    "EnableCompression": true,
    // ↳ Habilita compresión gzip/deflate de respuestas HTTP
    //   Reduce el tamaño de las respuestas en ~70%
    
    "EnableCaching": true,
    // ↳ Habilita caché de respuestas HTTP en memoria
    //   Mejora performance para requests repetidas
    
    // 🔐 === CONFIGURACIÓN JWT ===
    "JwtSecretKey": "super_secret_jwt_key_for_testing_purposes_minimum_32_chars",
    // ↳ Clave secreta para firmar/validar tokens JWT (mínimo 32 caracteres)
    //   ⚠️ CAMBIAR en producción por una clave cryptográficamente segura
    
    "JwtExcludedPaths": ["/dev/ping", "/dev/echo", "/dev/headers"],
    // ↳ Rutas que NO requieren validación JWT incluso si tienen [Authorize]
    //   Útil para endpoints de desarrollo y health checks
    
    // 🔑 === CONFIGURACIÓN API KEYS ===
    "EnableApiKeys": false,
    // ↳ Habilita/deshabilita el middleware de validación de API Keys
    //   false: No valida API Keys globalmente
    //   true: Requiere API Key válida en header X-API-Key
    
    // 🚦 === CONFIGURACIÓN RATE LIMITING ===
    "EnableRateLimiting": true,
    // ↳ Habilita/deshabilita el sistema de rate limiting
    //   Controla la cantidad de requests por ventana de tiempo
    
    // 🛡️ === CONFIGURACIÓN DE SEGURIDAD IP ===
    "IpWhitelist": ["127.0.0.1", "::1", "192.168.0.0/16", "10.0.0.0/8"],
    // ↳ Lista de IPs/rangos permitidos GLOBALMENTE (aplicado ANTES de handlers)
    //   Formato soportado: IP individual, CIDR, rangos IPv4/IPv6
    
    "IpBlacklist": [],
    // ↳ Lista de IPs/rangos BLOQUEADOS globalmente
    //   Tiene precedencia sobre whitelist
    
    "IpMode": "Mixed",
    // ↳ Modo de validación IP: "Whitelist", "Blacklist", "Mixed"
    //   Mixed: aplica tanto whitelist como blacklist
    
    "EnableIpValidationLogging": true,
    // ↳ Habilita logging detallado de validaciones IP
    //   Útil para debugging y auditoría de accesos
    
    "LogAllIpAttempts": true,
    // ↳ Registra TODOS los intentos de conexión IP (incluso exitosos)
    //   false: solo loggea rechazos y errores
    
    // 📊 === CONFIGURACIÓN DE TRACING Y MONITOREO ===
    "EnableRequestTracing": true,
    // ↳ Habilita tracing completo de requests HTTP
    //   Registra inicio, duración, status code de cada request
    
    "SlowRequestThresholdMs": 2000,
    // ↳ Umbral para marcar requests como "lentas" (2 segundos)
    //   Requests que excedan este tiempo generan logs de WARNING
    
    "TracingExcludedPaths": ["/dev/ping"],
    // ↳ Rutas excluidas del tracing para evitar spam en logs
    //   Útil para health checks muy frecuentes
    
    // 📝 === CONFIGURACIÓN DE LOGGING AVANZADO ===
    "EnableDetailedLogging": true,
    // ↳ Habilita logging detallado del sistema
    //   Incluye información de políticas, resolución, etc.
    
    "LogSecurityEvents": true,
    // ↳ Registra todos los eventos de seguridad
    //   Accesos denegados, validaciones fallidas, etc.
    
    "TrackPerformanceMetrics": true,
    // ↳ Habilita recopilación de métricas de performance
    //   CPU, memoria, tiempos de respuesta, etc.
    
    "LogPolicyResolution": true,
    // ↳ Loggea cómo se resuelven las políticas de seguridad
    //   Muestra qué política (clase/método/config) se aplica a cada endpoint
    
    "ValidateHandlerPolicyConflicts": true
    // ↳ Valida conflictos de políticas en tiempo de inicio
    //   Detecta overlaps entre políticas globales y específicas
  }
}
```

#### **🚦 RateLimitConfig - Control de Tráfico**

```json
{
  "RateLimitConfig": {
    // 🎯 === LÍMITES POR DEFECTO ===
    "DefaultRequestLimit": 1000,
    // ↳ Requests permitidas por ventana para endpoints SIN [RateLimit]
    
    "DefaultTimeWindow": "00:01:00",
    // ↳ Ventana de tiempo por defecto (1 minuto formato HH:MM:SS)
    
    // ⚡ === CONFIGURACIÓN DE BURST ===
    "BurstLimit": 500,
    // ↳ Requests permitidas en ráfaga antes de aplicar throttling
    
    "WindowSize": "00:00:10",
    // ↳ Tamaño de ventana para detección de burst (10 segundos)
    
    // 🎯 === REGLAS ESPECÍFICAS (LEGACY) ===
    "EndpointSpecificRules": {
      // ↳ Reglas por endpoint específico (DEPRECATED)
      //   Los atributos [RateLimit] tienen PRECEDENCIA sobre estas reglas
      "/legacy-endpoint-without-attributes": {
        "RequestLimit": 5000,
        "TimeWindow": "00:01:00"
      }
    },
    
    // 👤 === REGLAS POR CLIENTE ===
    "ClientSpecificRules": {},
    // ↳ Reglas específicas por IP de cliente (vacío = no usa)
    
    // 🏷️ === SISTEMA DE ETIQUETAS ===
    "GlobalTags": ["handler-first"],
    "IndividualTags": ["attribute-precedence"]
    // ↳ Tags para categorización y priorización de reglas
  }
}
```

#### **🔑 ApiKeyConfig - Gestión de API Keys**

```json
{
  "ApiKeyConfig": {
    "HeaderName": "X-API-Key",
    // ↳ Nombre del header HTTP donde se envía la API key
    
    "RequireApiKey": false,
    // ↳ Requiere API key válida para TODOS los endpoints
    //   false: solo endpoints con configuración específica
    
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
      // ↳ Cada key tiene nombre descriptivo, roles asignados y estado
    }
  }
}
```

#### **🔐 CredentialConfig - Gestión de Credenciales**

```json
{
  "CredentialConfig": {
    // 🔑 === CONFIGURACIÓN JWT ===
    "JwtExpirationMinutes": 60,
    // ↳ Tiempo de vida de tokens JWT (1 hora)
    
    "JwtIssuer": "FastApi_NetCore",
    "JwtAudience": "FastApi_NetCore",
    // ↳ Issuer y Audience para validación JWT
    
    // 🔄 === REFRESH TOKENS ===
    "RefreshTokenExpirationDays": 30,
    // ↳ Tiempo de vida de refresh tokens (30 días)
    
    "AllowMultipleRefreshTokens": false,
    // ↳ Permite múltiples refresh tokens activos por usuario
    
    "EnableRefreshTokenRotation": true,
    // ↳ Rota refresh tokens en cada uso (mayor seguridad)
    
    // 🗝️ === API KEYS DINÁMICAS ===
    "ApiKeyExpirationDays": 365,
    "MaxApiKeysPerUser": 10,
    "ApiKeyPrefix": "fapi_",
    // ↳ Configuración para API keys generadas dinámicamente
    
    // 🔐 === CONFIGURACIÓN DE SEGURIDAD ===
    "TokenExpirationWarningMinutes": 10,
    // ↳ Tiempo antes de expiración para enviar warnings
    
    "EnableDetailedAuthLogging": true,
    // ↳ Logging detallado de eventos de autenticación
    
    // 🚦 === RATE LIMITING PARA AUTH ===
    "LoginAttemptsPerMinute": 10,
    "ApiKeyGenerationPerDay": 5,
    "TokenRefreshPerMinute": 5,
    // ↳ Límites específicos para operaciones de autenticación
    
    // 🗄️ === PERSISTENCIA ===
    "StorageType": "InMemory",
    // ↳ Tipo de almacenamiento: "InMemory", "Database", "Redis"
    
    "CleanupExpiredTokensDays": 7,
    // ↳ Frecuencia de limpieza de tokens expirados
    
    // 🌐 === CORS Y ACCESO EXTERNO ===
    "AllowedOrigins": ["http://localhost:3000", "http://localhost:8080"],
    // ↳ Orígenes permitidos para CORS en endpoints de auth
    
    "EnableExternalTokenValidation": true,
    // ↳ Permite validación de tokens de proveedores externos
    
    // 📊 === MONITOREO ===
    "EnableAuthMetrics": true,
    "EnableSecurityAlerts": true
    // ↳ Habilita métricas y alertas de seguridad
  }
}
```

#### **🗄️ ConnectionStrings - Base de Datos**

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=localhost;Database=App;User Id=sa;Password=Password123;"
    // ↳ Cadena de conexión a SQL Server para persistencia
    //   ⚠️ Solo para futura implementación, actualmente usa InMemory
  }
}
```

### 🌍 **Control de Entorno**

El proyecto controla el comportamiento a través de la propiedad `IsProduction` en `appsettings.json`:

| Modo | IsProduction | Comportamiento |
|------|-------------|----------------|
| **Development** | `false` | ✅ Bypass de autenticación con `mode_dev`<br/>✅ Logging detallado habilitado<br/>✅ Validaciones relajadas<br/>✅ Endpoints de desarrollo activos |
| **Production** | `true` | 🔒 Seguridad máxima aplicada<br/>🔒 Sin bypass de autenticación<br/>📊 Logging optimizado<br/>🚫 Endpoints de desarrollo deshabilitados |

#### **🔄 Cambio de Modo**

**Opción 1: Editar `appsettings.json`**
```json
{
  "ServerConfig": {
    "IsProduction": true  // Cambiar a true para modo Production
  }
}
```

**Opción 2: Variable de entorno (recomendado para producción)**
```bash
# Windows
set ServerConfig__IsProduction=true
dotnet run

# Linux/Mac  
export ServerConfig__IsProduction=true
dotnet run
```

> **💡 Ventaja**: Un solo archivo de configuración evita conflictos y simplifica el despliegue. Las variables de entorno override las configuraciones según sea necesario.

---

## 🛡️ Políticas de Seguridad

### 📋 **Ejemplos de Políticas por Controlador**

#### **🔒 Controlador con Política Global (Recomendado)**

> **⚠️ IMPORTANTE**: Usar **`internal`** para clases y métodos de handlers, **NO** `public`. Esto mantiene la API interna del ensamblado.

```csharp
/// <summary>
/// Todas las operaciones administrativas requieren JWT + rol Admin
/// </summary>
[Authorize(Type = AuthorizationType.JWT, Roles = "Admin")]
[RateLimit(30, 600)] // 30 operaciones por 10 minutos
internal class AdminSystemHandlers
{
    [RouteConfiguration("/admin/system/health", HttpMethodType.GET)]
    internal async Task SystemHealth(HttpListenerContext context)
    {
        // ✅ Hereda: JWT + Admin + Rate limit automáticamente
    }

    [RouteConfiguration("/admin/system/gc-collect", HttpMethodType.POST)]
    internal async Task ForceGC(HttpListenerContext context)
    {
        // ✅ Hereda: JWT + Admin + Rate limit automáticamente
    }
}
```

#### **🎯 Controlador con Políticas Específicas por Método**
```csharp
/// <summary>
/// Controlador con autenticación selectiva
/// </summary>
[RateLimit(1000, 60)] // Solo rate limiting global
internal class PublicApiHandlers
{
    [RouteConfiguration("/api/public/status", HttpMethodType.GET)]
    internal async Task GetStatus(HttpListenerContext context)
    {
        // ✅ Público: Solo rate limiting aplicado
    }

    [RouteConfiguration("/api/public/user-info", HttpMethodType.GET)]
    [Authorize(Type = AuthorizationType.JWT)] // Específico del método
    internal async Task GetUserInfo(HttpListenerContext context)
    {
        // ✅ Método específico: JWT requerido
    }
}
```

#### **🌐 Controlador con Restricciones de IP**
```csharp
/// <summary>
/// Configuración del sistema - Solo desde redes administrativas
/// </summary>
[Authorize(Type = AuthorizationType.JWT, Roles = "Admin,SuperAdmin")]
[IpRange(new[] { "127.0.0.1", "::1", "192.168.1.0/24" })] // IPs administrativas
[RateLimit(10, 300)] // Muy restrictivo
internal class SystemConfigurationHandlers
{
    [RouteConfiguration("/system/configuration", HttpMethodType.GET)]
    internal async Task GetConfiguration(HttpListenerContext context)
    {
        // ✅ Requiere: JWT + Admin + IP válida
    }
}
```

### 🔍 **Validación de Políticas en Tiempo de Compilación**

El framework incluye **Roslyn Analyzers** que validan las políticas durante la compilación:

```bash
# Durante dotnet build se ejecuta validación automática:
🔍 FastApi NetCore Analyzers v1.0.0 - Validating global policies...
🔍 Running Advanced Global Policy Validation...
✅ SUCCESS: All global policy rules are followed correctly!
```

---

## 🎛️ CPanel de Administración

**FastApi NetCore** incluye un **panel de administración completo** (CPanel) con interfaz web y API REST que se ejecuta en un puerto separado (15100 por defecto).

### 📊 Capacidades del CPanel

| Sección | Funcionalidad |
|---------|---------------|
| **Status** | Health check, uptime, métricas del servidor |
| **WAF** | Reglas de Web Application Firewall |
| **Tenants** | Gestión de tenants multi-tenant |
| **Settings** | Configuración dinámica del servidor |
| **Events** | Stream de eventos en tiempo real (SSE) |
| **Contracts** | Gestión de contratos de API |
| **Auth** | Autenticación de administradores |
| **Notifications** | Configuración de canales (Console/SSE/Webhook/Email) |
| **Traffic** | Métricas de tráfico en tiempo real |

### 🔌 Acceso

```
URL: http://localhost:15100/cpanel/
Credenciales: admin@cpanel.local / admin123 (demo)
```

### 📡 Eventos Real-Time

El CPanel soporta notificaciones por múltiples canales configurables en `appsettings.json`:

```json
{
  "CpanelConfig": {
    "NotificationChannels": {
      "Console": { "Enabled": true, "MinSeverity": "Warning" },
      "SSE": { "Enabled": true, "MinSeverity": "Debug" },
      "Webhook": { "Enabled": false, "Url": "http://localhost:9000/webhook", "MinSeverity": "Error" },
      "Email": { "Enabled": false, "SmtpHost": "smtp.example.com", "MinSeverity": "Critical" }
    }
  }
}
```

### 🧪 Testing E2E del CPanel

```powershell
# Ejecuta tests automatizados del CPanel con Playwright
.\Tests\Run-Tests.ps1 -ApiPort 15099 -CpanelPort 15100
```

---

## 📡 Testing con Postman

### 🚀 **Configuración Inicial de Colección**

1. **Crea nueva colección**: `FastApi NetCore API Tests`
2. **Variables de entorno**:
   ```
   base_url: http://localhost:8080
   api_key: demo-key-12345
   admin_key: admin-key-67890
   ```

### 🔓 **Testing de Endpoints Públicos**

#### **Health Check**
```http
GET {{base_url}}/health
Accept: application/json
```

**Respuesta esperada (200)**:
```json
{
  "Status": "Healthy",
  "Service": "FastApi NetCore", 
  "Version": "1.0.0",
  "Timestamp": "2025-09-10T21:44:34.8828562Z",
  "Environment": "Development",
  "Uptime": 819,
  "Security": {
    "PolicyApplied": "Rate limited - 1000 requests per minute",
    "AuthRequired": false,
    "PublicEndpoint": true
  }
}
```

#### **Development Ping**
```http
GET {{base_url}}/dev/ping
Accept: application/json
```

**Respuesta esperada (200)**:
```json
{
  "Message": "🏓 Ping Response",
  "Description": "Simple ping endpoint for connectivity testing", 
  "Response": "pong",
  "ServerTime": "2025-09-10T21:44:48.1653524Z",
  "RequestInfo": {
    "Method": "GET",
    "ClientIP": "::1",
    "UserAgent": "PostmanRuntime/7.32.2"
  }
}
```

### 🔒 **Testing de Endpoints Protegidos**

#### **Endpoint Admin (Sin Autenticación - Debe Fallar)**
```http
GET {{base_url}}/admin/system/detailed-health
Accept: application/json
```

**Respuesta esperada (401)**:
```json
{
  "Error": "Unauthorized",
  "Message": "Missing or invalid authorization header",
  "Timestamp": "2025-09-10T21:45:10.0189358Z"
}
```

#### **Endpoint Admin (Con Development Mode)**
```http
POST {{base_url}}/admin/system/gc-collect
Content-Type: application/json

{
  "mode_dev": true,
  "comment": "Development authentication bypass"
}
```

**Respuesta esperada (200)**:
```json
{
  "Message": "🗑️ Garbage Collection Forced (Admin Operation)",
  "Description": "Manual garbage collection triggered - Admin only operation",
  "Operation": {
    "Action": "FORCE_GC", 
    "Status": "COMPLETED",
    "ExecutionTimeMs": 7,
    "Timestamp": "2025-09-10T21:46:15.8606016Z"
  },
  "MemoryStats": {
    "BeforeGC_MB": 7,
    "AfterGC_MB": -2, 
    "FreedMemory_MB": 9
  },
  "Security": {
    "AuthRequired": "JWT + Admin Role (GLOBAL policy)",
    "RateLimit": "30 operations per 10 minutes (GLOBAL policy)",
    "AccessLevel": "System Administrators Only"
  }
}
```

#### **Testing con JWT Token Inválido**
```http
GET {{base_url}}/system/configuration
Authorization: Bearer invalid_jwt_token_here
Accept: application/json
```

**Respuesta esperada (401)**:
```json
{
  "Error": "Unauthorized",
  "Message": "Invalid token", 
  "Timestamp": "2025-09-10T21:48:08.8614409Z"
}
```

### 📊 **Testing de Rate Limiting**

#### **Prueba de Múltiples Requests**
```http
# Ejecutar varias veces rápidamente
GET {{base_url}}/dev/ping
Accept: application/json
```

**Comportamiento esperado**:
- Primeras 1000 requests/minuto: **Status 200** ✅
- Requests excedentes: **Status 429** (Too Many Requests) 🚫

### 🔑 **Testing con API Keys**

#### **Con API Key Válida** (cuando `EnableApiKeys: true`)
```http
GET {{base_url}}/protected-endpoint
X-API-Key: {{api_key}}
Accept: application/json
```

#### **Sin API Key** (cuando requerida)
```http
GET {{base_url}}/protected-endpoint
Accept: application/json
```

**Respuesta esperada (401)**:
```json
{
  "Error": "Unauthorized",
  "Message": "API key is required"
}
```

### 🔐 **Autenticación JWT Completa**

#### **1. Obtener Token JWT (Login)**

**cURL:**
```bash
curl -X POST http://localhost:8080/auth/login \
  -H "Content-Type: application/json" \
  -d '{
    "username": "admin",
    "password": "admin123"
  }'
```

**Postman:**
```http
POST {{base_url}}/auth/login
Content-Type: application/json

{
  "username": "admin",
  "password": "admin123"
}
```

**Respuesta exitosa (200):**
```json
{
  "accessToken": "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9...",
  "refreshToken": "rYiOiJIUzI1NiIsInR5cCI6IkpXVCJ9...",
  "tokenType": "Bearer",
  "expiresIn": 3600,
  "user": {
    "userId": "admin",
    "username": "admin",
    "roles": ["Admin"],
    "email": "admin@fastapi.com"
  }
}
```

#### **2. Usar Token JWT en Requests Protegidas**

**cURL:**
```bash
# Usar el token obtenido en el paso anterior
curl -X GET http://localhost:8080/admin/system/detailed-health \
  -H "Authorization: Bearer eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9..." \
  -H "Accept: application/json"
```

**Postman:**
```http
GET {{base_url}}/admin/system/detailed-health
Authorization: Bearer {{jwt_token}}
Accept: application/json
```

#### **3. Refresh Token (Renovar Token)**

**cURL:**
```bash
curl -X POST http://localhost:8080/auth/refresh \
  -H "Content-Type: application/json" \
  -d '{
    "refreshToken": "rYiOiJIUzI1NiIsInR5cCI6IkpXVCJ9..."
  }'
```

**Postman:**
```http
POST {{base_url}}/auth/refresh
Content-Type: application/json

{
  "refreshToken": "{{refresh_token}}"
}
```

#### **4. Logout (Invalidar Token)**

**cURL:**
```bash
curl -X POST http://localhost:8080/auth/logout \
  -H "Authorization: Bearer eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9..." \
  -H "Content-Type: application/json" \
  -d '{
    "refreshToken": "rYiOiJIUzI1NiIsInR5cCI6IkpXVCJ9..."
  }'
```

**Postman:**
```http
POST {{base_url}}/auth/logout
Authorization: Bearer {{jwt_token}}
Content-Type: application/json

{
  "refreshToken": "{{refresh_token}}"
}
```

#### **5. Generar API Key (Con JWT)**

**cURL:**
```bash
curl -X POST http://localhost:8080/auth/api-keys \
  -H "Authorization: Bearer eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9..." \
  -H "Content-Type: application/json" \
  -d '{
    "name": "Mi API Key de Producción",
    "roles": ["User", "Admin"],
    "expirationDays": 365
  }'
```

**Postman:**
```http
POST {{base_url}}/auth/api-keys
Authorization: Bearer {{jwt_token}}
Content-Type: application/json

{
  "name": "Mi API Key de Producción",
  "roles": ["User", "Admin"],
  "expirationDays": 365
}
```

### 📋 **Colección Postman Completa**

#### **Variables de Entorno:**
```json
{
  "base_url": "http://localhost:8080",
  "jwt_token": "",
  "refresh_token": "",
  "admin_username": "admin",
  "admin_password": "admin123",
  "user_username": "user",
  "user_password": "user123"
}
```

#### **Scripts de Pre-request (para login automático):**
```javascript
// En el request de login - Test tab
if (responseCode.code === 200) {
    var jsonData = JSON.parse(responseBody);
    pm.environment.set("jwt_token", jsonData.accessToken);
    pm.environment.set("refresh_token", jsonData.refreshToken);
}
```

#### **Headers Automáticos:**
```
Authorization: Bearer {{jwt_token}}
Content-Type: application/json
Accept: application/json
```

### 🔍 **Usuarios de Prueba Disponibles**

| Usuario | Contraseña | Roles | Descripción |
|---------|------------|-------|-------------|
| `admin` | `admin123` | `["Admin"]` | Usuario administrador completo |
| `user` | `user123` | `["User"]` | Usuario estándar |

### 🚨 **Manejo de Errores JWT**

#### **Token Expirado (401):**
```json
{
  "Error": "Unauthorized",
  "Message": "Token has expired",
  "Timestamp": "2025-09-11T22:30:00Z"
}
```

#### **Token Inválido (401):**
```json
{
  "Error": "Unauthorized", 
  "Message": "Invalid token",
  "Timestamp": "2025-09-11T22:30:00Z"
}
```

#### **Roles Insuficientes (403):**
```json
{
  "Error": "Forbidden",
  "Message": "Insufficient permissions. Required roles: [Admin]",
  "Timestamp": "2025-09-11T22:30:00Z"
}
```

## 🔬 Ejemplos de Endpoints

> **⚠️ Importante sobre Access Modifiers**: Todas las clases de handlers y métodos de endpoints deben usar el modificador de acceso `internal` en lugar de `public`. Esto es parte de las convenciones de arquitectura del framework para mantener el encapsulamiento apropiado.

### 📊 **Catálogo de Endpoints Disponibles**

| Endpoint | Método | Autenticación | Rate Limit | Descripción |
|----------|--------|---------------|------------|-------------|
| `/health` | GET | ❌ Público | 1000/min | Health check del sistema |
| `/dev/ping` | GET | ❌ Público | 1000/min | Ping para connectivity testing |
| `/security/demo/ip-info` | GET | ❌ Público | 100/5min | Demo de información de IP |
| `/admin/system/detailed-health` | GET | 🔒 JWT + Admin | 30/10min | Health check detallado (Admin) |
| `/admin/system/gc-collect` | POST | 🔒 JWT + Admin | 30/10min | Forzar garbage collection |
| `/admin/system/environment` | GET | 🔒 JWT + Admin | 30/10min | Variables de entorno |
| `/system/configuration` | GET | 🔒 JWT + Admin + IP | 10/5min | Configuración del sistema |
| `/auth/login` | POST | ❌ Público | 10/min | Autenticación de usuarios |

### 🛠️ **Ejemplo: Endpoint Completo con Todas las Características**

```csharp
/// <summary>
/// Endpoint administrativo con máxima seguridad
/// </summary>
[Authorize(Type = AuthorizationType.JWT, Roles = "Admin,SuperAdmin")]
[IpRange(new[] { "127.0.0.1", "::1", "192.168.1.0/24" })]
[RateLimit(5, 300)] // Solo 5 requests cada 5 minutos
[RouteConfiguration("/admin/system/critical-operation", HttpMethodType.POST)]
internal async Task CriticalSystemOperation(HttpListenerContext context)
{
    try
    {
        // 1. Obtener servicios inyectados
        var responseHandler = context.GetService<IHttpResponseHandler>();
        var logger = context.GetService<ILoggerService>();
        
        // 2. Validar usuario autenticado
        var principal = context.GetUserPrincipal();
        var userName = principal?.Identity?.Name ?? "Unknown";
        
        // 3. Leer y validar body de la request
        string requestBody = await ReadRequestBody(context.Request);
        var operationData = JsonSerializer.Deserialize<CriticalOperationRequest>(requestBody);
        
        // 4. Logging de operación crítica
        logger.LogWarning($"[CRITICAL-OP] User {userName} executing: {operationData.Operation}");
        
        // 5. Ejecutar operación
        var result = await ExecuteCriticalOperation(operationData);
        
        // 6. Respuesta estructurada
        var response = new
        {
            Message = "🚨 Critical Operation Executed",
            Operation = operationData.Operation,
            ExecutedBy = userName,
            Timestamp = DateTime.UtcNow,
            Result = result,
            Security = new
            {
                AuthRequired = "JWT + Admin/SuperAdmin roles",
                IpRestricted = "Local networks only", 
                RateLimit = "5 operations per 5 minutes",
                AuditLogged = true
            }
        };
        
        await responseHandler.SendAsync(context, response, true);
    }
    catch (Exception ex)
    {
        await ErrorHandler.SendErrorResponse(context, HttpStatusCode.InternalServerError, 
            $"Critical operation failed: {ex.Message}");
    }
}
```

### 🔐 **Body Request Examples**

#### **Development Mode (Solo en Development)**
```json
{
  "mode_dev": true,
  "operation": "restart_service",
  "parameters": {
    "service_name": "cache_service",
    "force": true
  }
}
```

#### **Production Mode (Con JWT válido)**
```json
{
  "operation": "backup_database",
  "parameters": {
    "backup_type": "full",
    "compression": true,
    "retention_days": 30
  },
  "confirmation_code": "BACKUP_CONFIRMED_2025"
}
```

### 📋 **Ejemplos Prácticos Completos**

#### **🔓 Endpoints Públicos (No Auth Requerida)**

**Health Check:**
```bash
# cURL
curl -X GET http://localhost:8080/health \
  -H "Accept: application/json"

# Postman
GET {{base_url}}/health
Accept: application/json
```

**Development Ping:**
```bash
# cURL
curl -X GET http://localhost:8080/dev/ping \
  -H "Accept: application/json"
  
# Postman  
GET {{base_url}}/dev/ping
Accept: application/json
```

**Información de IP (Demo):**
```bash
# cURL
curl -X GET http://localhost:8080/security/demo/ip-info \
  -H "Accept: application/json"

# Postman
GET {{base_url}}/security/demo/ip-info
Accept: application/json
```

#### **🔒 Endpoints Protegidos con JWT**

**Health Check Detallado (Admin):**
```bash
# cURL
curl -X GET http://localhost:8080/admin/system/detailed-health \
  -H "Authorization: Bearer YOUR_JWT_TOKEN_HERE" \
  -H "Accept: application/json"

# Postman
GET {{base_url}}/admin/system/detailed-health
Authorization: Bearer {{jwt_token}}
Accept: application/json
```

**Forzar Garbage Collection (Admin + POST):**
```bash
# cURL - Development Mode
curl -X POST http://localhost:8080/admin/system/gc-collect \
  -H "Content-Type: application/json" \
  -d '{"mode_dev": true, "comment": "Force GC for testing"}'

# cURL - Production Mode (JWT)
curl -X POST http://localhost:8080/admin/system/gc-collect \
  -H "Authorization: Bearer YOUR_JWT_TOKEN_HERE" \
  -H "Content-Type: application/json" \
  -d '{}'

# Postman - Development
POST {{base_url}}/admin/system/gc-collect
Content-Type: application/json

{"mode_dev": true, "comment": "Force GC for testing"}

# Postman - Production  
POST {{base_url}}/admin/system/gc-collect
Authorization: Bearer {{jwt_token}}
Content-Type: application/json

{}
```

**Variables de Entorno del Sistema (Admin):**
```bash
# cURL
curl -X GET http://localhost:8080/admin/system/environment \
  -H "Authorization: Bearer YOUR_JWT_TOKEN_HERE" \
  -H "Accept: application/json"

# Postman
GET {{base_url}}/admin/system/environment
Authorization: Bearer {{jwt_token}}
Accept: application/json
```

#### **🛡️ Endpoints con Restricciones IP + JWT**

**Configuración del Sistema (Admin + IP Restringida):**
```bash
# cURL (solo desde IPs permitidas: 127.0.0.1, ::1, 192.168.1.0/24)
curl -X GET http://localhost:8080/system/configuration \
  -H "Authorization: Bearer YOUR_JWT_TOKEN_HERE" \
  -H "Accept: application/json"

# Postman
GET {{base_url}}/system/configuration
Authorization: Bearer {{jwt_token}}
Accept: application/json
```

**Métricas del Sistema:**
```bash
# cURL
curl -X GET http://localhost:8080/system/metrics \
  -H "Authorization: Bearer YOUR_JWT_TOKEN_HERE" \
  -H "Accept: application/json"

# Postman
GET {{base_url}}/system/metrics
Authorization: Bearer {{jwt_token}}
Accept: application/json
```

#### **🔧 Endpoints de Desarrollo/Testing**

**Echo Request (Devuelve lo que envías):**
```bash
# cURL
curl -X POST http://localhost:8080/dev/echo \
  -H "Content-Type: application/json" \
  -d '{"message": "Hello FastApi NetCore!", "timestamp": "2025-09-11T22:30:00Z"}'

# Postman
POST {{base_url}}/dev/echo
Content-Type: application/json

{
  "message": "Hello FastApi NetCore!",
  "timestamp": "2025-09-11T22:30:00Z",
  "custom_data": {
    "user": "developer",
    "environment": "testing"
  }
}
```

**Headers Information:**
```bash
# cURL
curl -X GET http://localhost:8080/dev/headers \
  -H "Accept: application/json" \
  -H "User-Agent: MiApp/1.0" \
  -H "X-Custom-Header: TestValue"

# Postman  
GET {{base_url}}/dev/headers
Accept: application/json
User-Agent: MiApp/1.0
X-Custom-Header: TestValue
```

**Respuesta Delayed (Testing Timeouts):**
```bash
# cURL - delay de 3 segundos
curl -X GET http://localhost:8080/dev/delay/3 \
  -H "Accept: application/json"

# Postman
GET {{base_url}}/dev/delay/{{delay_seconds}}
Accept: application/json
```

**Status Code Personalizado:**
```bash
# cURL - retorna status 418 (I'm a teapot)
curl -X GET http://localhost:8080/dev/status/418 \
  -H "Accept: application/json"

# Postman
GET {{base_url}}/dev/status/{{status_code}}
Accept: application/json
```

#### **⚡ Endpoints de Performance Testing**

**Response Rápida:**
```bash
# cURL
curl -X GET http://localhost:8080/dev/perf/fast \
  -H "Accept: application/json"

# Postman
GET {{base_url}}/dev/perf/fast
Accept: application/json
```

**Test de Concurrencia:**
```bash
# cURL
curl -X GET http://localhost:8080/dev/perf/concurrent-test \
  -H "Accept: application/json"

# Postman
GET {{base_url}}/dev/perf/concurrent-test
Accept: application/json
```

**CPU Intensivo (Rate Limited: 20/5min):**
```bash
# cURL
curl -X GET http://localhost:8080/dev/perf/cpu-intensive \
  -H "Accept: application/json"

# Postman
GET {{base_url}}/dev/perf/cpu-intensive
Accept: application/json
```

**Test de Memoria:**
```bash
# cURL
curl -X GET http://localhost:8080/dev/perf/memory-test \
  -H "Accept: application/json"

# Postman
GET {{base_url}}/dev/perf/memory-test
Accept: application/json
```

**Respuesta Grande (Large Payload):**
```bash
# cURL
curl -X GET http://localhost:8080/dev/perf/large-response \
  -H "Accept: application/json"

# Postman
GET {{base_url}}/dev/perf/large-response
Accept: application/json
```

### 📦 **JSON Body Schemas**

#### **LoginRequest:**
```json
{
  "username": "string",     // Required: Nombre de usuario
  "password": "string"      // Required: Contraseña
}
```

#### **RefreshTokenRequest:**
```json
{
  "refreshToken": "string"  // Required: Refresh token válido
}
```

#### **CreateApiKeyRequest:**
```json
{
  "name": "string",         // Required: Nombre descriptivo de la API key
  "roles": ["string"],      // Optional: Roles asignados ["User", "Admin"]
  "expirationDays": 365     // Optional: Días hasta expiración (default: 365)
}
```

#### **LogoutRequest:**
```json
{
  "refreshToken": "string"  // Optional: Refresh token a invalidar
}
```

#### **Development Mode Request:**
```json
{
  "mode_dev": true,         // Required: Habilita bypass de autenticación
  "comment": "string",      // Optional: Comentario para auditoría
  "additional_data": {}     // Optional: Datos adicionales específicos del endpoint
}
```

### 🔧 **Headers Requeridos por Tipo de Endpoint**

| Tipo de Endpoint | Headers Obligatorios | Headers Opcionales |
|------------------|---------------------|-------------------|
| **Público** | `Accept: application/json` | `User-Agent`, `X-Request-ID` |
| **JWT Protegido** | `Authorization: Bearer <token>`<br/>`Accept: application/json` | `User-Agent`, `X-Request-ID` |
| **Con Body (POST)** | `Content-Type: application/json` | `Content-Length` |
| **API Key** | `X-API-Key: <key>` | - |
| **CORS** | `Origin: <domain>` | `Access-Control-Request-*` |

---

## 🚦 Rate Limiting y Performance

### 📊 **Configuración por Endpoint**

| Tipo de Endpoint | Rate Limit | Justificación |
|------------------|------------|---------------|
| **🔓 Públicos** | 1000/min | Acceso general, monitoring |
| **🔒 Autenticados** | 200/min | Operaciones de usuario |
| **👑 Admin** | 30/10min | Operaciones críticas |
| **🚨 Críticos** | 5/5min | Máxima protección |

### ⚡ **Optimizaciones de Performance**

#### **Pipeline Optimizado**
```
Request → Tracing → Throttle → Cache → Compress → Auth → Route → Response
   ↓         ↓         ↓        ↓        ↓        ↓      ↓        ↓
 0.1ms    0.2ms     0.1ms    0.5ms    1.0ms    0.3ms  2.0ms   0.5ms
```

#### **Configuración de Alta Concurrencia**
```json
{
  "ServerConfig": {
    "MaxConcurrentConnections": 10000,
    "EnableCompression": true,
    "EnableCaching": true,
    "EnableRequestTracing": true,
    "SlowRequestThresholdMs": 2000
  }
}
```

### 🔧 **Arquitectura de Optimizaciones de Rendimiento**

El framework implementa múltiples capas de optimización para maximizar throughput y reducir latencia:

#### **1. Memory Stream Pooling (FASE 1)**
```
┌─────────────────────────────────────────────────────────────┐
│                    MemoryStreamPool                         │
├─────────────────────────────────────────────────────────────┤
│  • Pool de MemoryStreams pre-allocados                     │
│  • Reset() en lugar de Dispose() para reutilización        │
│  • Thread-safe con ConcurrentBag<T>                        │
│  • Beneficio: ↓ GC pressure, ↓ allocation overhead         │
└─────────────────────────────────────────────────────────────┘
```

#### **2. Buffer Pooling (FASE 1)**
```
┌─────────────────────────────────────────────────────────────┐
│                      BufferPool                             │
├─────────────────────────────────────────────────────────────┤
│  • ArrayPool<byte> compartido para I/O operations          │
│  • Buffers pre-allocados (4KB, 8KB, 16KB, 64KB)          │
│  • ClearArray=true al retornar para seguridad              │
│  • Métricas: TotalRents, TotalReturns, HitRate            │
└─────────────────────────────────────────────────────────────┘
```

#### **3. Counter IDs en lugar de GUIDs (FASE 1)**
```
┌─────────────────────────────────────────────────────────────┐
│              Interlocked.Increment vs Guid.NewGuid()        │
├─────────────────────────────────────────────────────────────┤
│  Antes: Guid.NewGuid().ToString("N")[..8] → 30-50ns      │
│  Ahora: Interlocked.Increment() → 3-5ns                    │
│  Beneficio: 10x más rápido para generation de IDs          │
└─────────────────────────────────────────────────────────────┘
```

#### **4. Lock-Free RPS Calculation (FASE 2)**
```
┌─────────────────────────────────────────────────────────────┐
│              TrafficMetricsService Sliding Window           │
├─────────────────────────────────────────────────────────────┤
│  • ConcurrentQueue<double> con bounded capacity (1000)      │
│  • Interlocked.Exchange para atomic updates                │
│  • Sin locks en hot path                                   │
│  • Beneficio: lock-free metrics collection                 │
└─────────────────────────────────────────────────────────────┘
```

#### **5. Server Engine Auto-Fallback (FASE 2)**
```
┌─────────────────────────────────────────────────────────────┐
│              HttpServerFactory + Fallback Events            │
├─────────────────────────────────────────────────────────────┤
│  Motor Architecture:                                       │
│  HttpSys (kernel) → Iocp → HttpListener (fallback)        │
│                                                              │
│  Events:                                                    │
│  • OnFallbackTriggered(source, reason, target)             │
│  • FallbackHistory:追踪 fallback attempts                  │
│                                                              │
│  Auto-detection via GC.GetGCMemoryInfo()                   │
└─────────────────────────────────────────────────────────────┘
```

#### **6. Hardware Performance Profiles**
```
┌─────────────────────────────────────────────────────────────┐
│           HardwarePerformanceProfile (5 tiers)              │
├─────────────────────────────────────────────────────────────┤
│  Tiny      (2GB RAM):   HttpListener, MinThreads=4        │
│  Standard  (4GB RAM):   Iocp, MinThreads=8                 │
│  Performance (8GB RAM): HttpSys, MinThreads=16            │
│  Production (12-16GB): HttpSys + pool tuning             │
│  Hyperscale (20-128GB): HttpSys + partition tuning        │
└─────────────────────────────────────────────────────────────┘
```

### 📈 **Resultados de Stress Testing**

| Metric | Value |
|--------|-------|
| **Target RPS** | 5,000 |
| **Actual RPS** | 10,877 |
| **Total Requests** | 380,776 |
| **Error Rate** | 0.02% |
| **P99 Latency** | 21ms |

*Test conditions: 30s duration, --quiet mode*

---

## 📊 Monitoreo y Observabilidad

### 🔍 **Logging Estructurado**

El framework genera logs estructurados para cada request:

```bash
[INFO] 2025-09-10 21:44:34 - Request started: GET /health
[INFO] 2025-09-10 21:44:34 - [POLICY-RESOLUTION] 🔍 SystemHealthHandlers.HealthCheck -> /health
[INFO] 2025-09-10 21:44:34 - Request completed: GET /health - Status: 200 - Duration: 2ms
```

### 📈 **Métricas de Performance**

```bash
[HTTP] Server started successfully:
        Endpoint: http://localhost:8080/
        Max Connections: 10000
        Request Tracing: Enabled
        Compression: Enabled
        Caching: Enabled
        Rate Limiting: Enabled
        Environment: Development
        Ready to accept connections...
```

### 🛡️ **Auditoría de Seguridad**

```bash
[IP-AUTH] ✅ ACCESS GRANTED:
        Path: /admin/system/detailed-health
        Client IP: 127.0.0.1 (IPv4)
        Method: Whitelist validation
        Reason: IP in global whitelist
        
[SECURITY-POLICY] Global policy for AdminSystemHandlers:
    Authorization: JWT + Roles=[Admin]
    Rate Limit: 30/600s
    Applied to: ALL methods in this controller
```

---

## 🧪 **Desarrollo y Testing Local**

### 🚀 **Ejecución Local (Desarrollo)**
```bash
# Clona el repositorio
git clone https://github.com/devcicm/FastApi-NetCore.git
cd FastApi-NetCore

# Ejecuta el proyecto
dotnet build
dotnet run

# Servidor disponible en: http://localhost:8080
```

### 🐳 **Docker (Experimentación)**
```dockerfile
FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY . .
EXPOSE 8080
ENTRYPOINT ["dotnet", "FastApi NetCore.dll"]
```

### ⚠️ **Nota Importante sobre Producción**

Este proyecto es **experimental y educativo**. Si necesitas una API para producción, considera usar:

- **ASP.NET Core Web API**: Framework oficial optimizado para producción
- **FastAPI (Python)**: Framework rápido y moderno
- **Express.js (Node.js)**: Framework ligero y establecido
- **Spring Boot (Java)**: Framework robusto y maduro

### 🔧 **Variables de Entorno para Testing**

```bash
# Configuración básica para experimentación
ServerConfig__IsProduction=false
ServerConfig__HttpPrefix=http://localhost:8080/
ServerConfig__EnableDetailedLogging=true

# Configuración de desarrollo
ServerConfig__DevelopmentAuthKeyword=mode_dev
ServerConfig__EnableRequestTracing=true
```

---

## 🔧 **Extensibilidad**

### 🛠️ **Crear Middleware Personalizado**

```csharp
internal class CustomSecurityMiddleware : IMiddleware
{
    internal async Task InvokeAsync(HttpListenerContext context, Func<Task> next)
    {
        // Tu lógica de seguridad personalizada
        if (await ValidateCustomSecurity(context))
        {
            await next(); // Continúa pipeline
        }
        else
        {
            // Rechaza request
            await ErrorHandler.SendErrorResponse(context, 
                HttpStatusCode.Forbidden, "Custom security validation failed");
        }
    }
}
```

### 📡 **Agregar Nuevo Endpoint**

```csharp
[RateLimit(100, 300)]
internal class MyCustomHandlers
{
    [RouteConfiguration("/api/custom/operation", HttpMethodType.POST)]
    [Authorize(Type = AuthorizationType.JWT)]
    internal async Task CustomOperation(HttpListenerContext context)
    {
        // Tu lógica personalizada
        var responseHandler = context.GetService<IHttpResponseHandler>();
        await responseHandler.SendAsync(context, new { 
            Message = "Custom operation executed successfully" 
        }, true);
    }
}
```

---

## 📚 **Recursos y Documentación**

- 📖 **[Roslyn Analyzers](RoslynAnalyzers/)**: Validadores de políticas en tiempo de compilación
- 🧪 **[Tests de Validación](Testers%20feactures/)**: Suite de tests para validar implementación
- ⚙️ **[Configuración](appsettings.json)**: Archivo de configuración principal
- 🛡️ **[Políticas de Seguridad](Core/Validation/)**: Validadores de políticas jerárquicas
- 🗄️ **[TenantDbProvisioner](TenantDbProvisioner/)**: Microservicio REST de aprovisionamiento de bases de datos multi-tenant para SQL Server

### 💡 **Contribuir al Proyecto**

1. Fork el repositorio
2. Crea una branch: `git checkout -b feature/nueva-caracteristica`
3. Commit tus cambios: `git commit -m "Add nueva caracteristica"`
4. Push a la branch: `git push origin feature/nueva-caracteristica`
5. Abre un Pull Request

---

## 📄 **Licencia**

Este proyecto está licenciado bajo la [Licencia MIT](LICENSE) - ver el archivo LICENSE para detalles.

---

⭐ **¿Te gusta el proyecto? ¡Dale una estrella en GitHub!**

🐛 **¿Encontraste un bug?** [Reporta un issue](https://github.com/devcicm/FastApi-NetCore/issues)

💬 **¿Tienes preguntas?** [Inicia una discusión](https://github.com/devcicm/FastApi-NetCore/discussions)

## Tenant Database Provisioning

La implementacion tecnica del provisionador SQL multi-tenant esta en [TenantDbProvisioner](TenantDbProvisioner/README.md). El procedimiento de release reversible esta en [TenantDbProvisioner/DEPLOYMENT.md](TenantDbProvisioner/DEPLOYMENT.md).
