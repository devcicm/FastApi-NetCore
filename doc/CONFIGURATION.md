# 📋 CONFIGURACIÓN - appsettings.json

## Resumen
El archivo `appsettings.json` es el archivo de configuración centralizado del servidor FastApi NetCore. Controla todos los aspectos del servidor: red, seguridad, autenticación, streaming, multi-tenant, y perfiles de rendimiento.

> **📌 Nota sobre Features Opcionales**: La sección 14 (Redis) está deshabilitada por defecto (`Enabled: false`). Habilítala solo si tienes un servidor Redis disponible. Redis es opcional para distribuir el streaming entre múltiples instancias.

**Ubicación del archivo:**
- **Proyecto raíz:** `appsettings.json`
- **Bin output:** `bin/Debug/net8.0/appsettings.json` (copiado automáticamente al build)
- **Clases de mapeo:** `Core/Configuration/*Config.cs`

---

## 1. 🌐 **ServerConfig** - Configuración General del Servidor

### Propósito
Configuración base del servidor HTTP, incluyendo comportamiento básico, timeouts, JWT, seguridad IP y logging.

### Campos

| Campo | Tipo | Default | Descripción |
|-------|------|---------|-------------|
| `HttpPrefix` | string | - | Prefijo HTTP. Ej: `http://+:15099/` (el `+` permite binding en todos los adaptadores de red) |
| `IsProduction` | bool | false | Modo producción. Desactiva autenticación simplificada y mensajes de error detallados |
| `DevelopmentAuthKeyword` | string | - | Palabra clave para autenticación de desarrollo (contenida en el body de la request) |

### ⚡ Performance & Connections
| Campo | Tipo | Default | Descripción |
|-------|------|---------|-------------|
| `ResponseTimeoutMilliseconds` | int | 30000 | Tiempo máximo de respuesta por request (30 segundos) |
| `MaxConcurrentConnections` | int | 10000 | Conexiones concurrentes máximas permitidas |
| `ConnectionTimeoutSeconds` | int | 30 | Timeout para establecer conexión |
| `EnableCompression` | bool | true | Habilita compresión gzip/deflate |
| `EnableCaching` | bool | true | Habilita caché de respuestas para endpoints específicos |

### 🔐 JWT Authentication
| Campo | Tipo | Default | Descripción |
|-------|------|---------|-------------|
| `JwtSecretKey` | string | - | Clave secreta para firmar tokens JWT (mínimo 32 caracteres) |
| `JwtExcludedPaths` | string[] | - | Rutas que no requieren validación JWT |

### 🚦 Rate Limiting
| Campo | Tipo | Default | Descripción |
|-------|------|---------|-------------|
| `EnableRateLimiting` | bool | true | Habilita limitación de requests por IP/cliente |

### 🛡️ IP Security
| Campo | Tipo | Default | Descripción |
|-------|------|---------|-------------|
| `IpWhitelist` | string[] | - | IPs/rangos CIDR permitidos (ej: `192.168.0.0/16`, `10.0.0.0/8`) |
| `IpBlacklist` | string[] | - | IPs/rangos bloqueados |
| `IpMode` | string | "Mixed" | Modo IP: `IPv4`, `IPv6`, o `Mixed` |
| `EnableIpValidationLogging` | bool | true | Log de validaciones de IP |
| `LogAllIpAttempts` | bool | false | Log de TODOS los intentos de conexión |

### 📊 Request Tracing
| Campo | Tipo | Default | Descripción |
|-------|------|---------|-------------|
| `EnableRequestTracing` | bool | true | Habilita tracking de requests con TraceId y CorrelationId |
| `SlowRequestThresholdMs` | int | 2000 | Requests más lentos que esto son marcados como "slow" |
| `TracingExcludedPaths` | string[] | - | Paths excluidos del tracing (ej: `/dev/ping`) |

### 📝 Logging
| Campo | Tipo | Default | Descripción |
|-------|------|---------|-------------|
| `EnableDetailedLogging` | bool | true | Logging exhaustivo del sistema |
| `LogSecurityEvents` | bool | true | Log de eventos de seguridad |
| `TrackPerformanceMetrics` | bool | true | Métricas de rendimiento |
| `LogPolicyResolution` | bool | true | Log de resolución de políticas |
| `ValidateHandlerPolicyConflicts` | bool | true | Valida conflictos entre configuración y atributos de handlers |

---

## 2. 🚦 **RateLimitConfig** - Limitación de Velocidad

### Propósito
Controla los límites de requests por cliente para prevenir abuso y ataques DoS.

### Campos

| Campo | Tipo | Default | Descripción |
|-------|------|---------|-------------|
| `DefaultRequestLimit` | int | 1000 | Requests máximos por ventana de tiempo |
| `DefaultTimeWindow` | TimeSpan | 00:01:00 | Ventana de tiempo (1 minuto) |
| `BurstLimit` | int | 500 | Requests adicionales permitidos en ráfaga |
| `WindowSize` | TimeSpan | 00:00:10 | Ventana para ráfagas (10 segundos) |
| `GlobalTags` | string[] | - | Tags globales para reglas de rate limiting |
| `IndividualTags` | string[] | - | Tags individuales para reglas específicas |

### Estructura de Reglas
```csharp
EndpointSpecificRules: { "/api/data": { RequestLimit: 100, TimeWindow: "00:01:00" } }
ClientSpecificRules: { "client-id": { RequestLimit: 500, TimeWindow: "00:01:00" } }
```

---

## 3. 🔑 **ApiKeyConfig** - Sistema de API Keys

### Propósito
Gestión de claves API para autenticación programática de servicios externos.

### Campos

| Campo | Tipo | Default | Descripción |
|-------|------|---------|-------------|
| `HeaderName` | string | "X-API-Key" | Nombre del header HTTP para la API key |
| `RequireApiKey` | bool | false | Requerir API key globalmente |
| `EnableDynamicGeneration` | bool | true | Permitir generar keys dinámicamente |
| `DefaultRoles` | string[] | ["User"] | Roles asignados por defecto a nuevas keys |
| `MaxKeysPerUser` | int | 10 | Keys máximo por usuario |
| `DefaultExpirationDays` | int | 365 | Días hasta expiración |
| `DefaultTtlSeconds` | int | 31536000 | TTL por defecto en segundos (365 días) |
| `StaticKeys` | object | {} | Keys estáticas predefinidas |

---

## 4. 🔐 **UsersConfig** - Usuarios de Producción

### Propósito
Usuarios para autenticación en producción usando password hash (más seguro).

### Formato
```json
"UsersConfig": {
  "Users": {
    "username": {
      "PasswordHash": "hash_sha256_en_base64",
      "Roles": ["Admin", "User"]
    }
  }
}
```

**Nota:** Este modo usa hash, no password en texto plano. Para desarrollo ver `DemoConfig`.

---

## 5. 🔐 **DemoConfig** - Usuarios de Desarrollo/Demo

### Propósito
Usuarios de demostración con password en texto plano (SOLO para desarrollo).

### Campos

| Campo | Tipo | Default | Descripción |
|-------|------|---------|-------------|
| `Users` | object | - | Diccionario de usuarios |

### Ejemplo
```json
"DemoConfig": {
  "Users": {
    "admin": { "Password": "admin123", "Roles": ["Admin", "User"] },
    "user": { "Password": "user123", "Roles": ["User"] }
  }
}
```

**⚠️ Advertencia:** Nunca usar en producción. Solo para desarrollo local.

---

## 6. 🔐 **CredentialConfig** - Gestión de Credenciales

### Propósito
Configuración centralizada de tokens JWT, refresh tokens, API keys y seguridad de autenticación.

### 🔑 JWT Token Settings
| Campo | Tipo | Default | Descripción |
|-------|------|---------|-------------|
| `JwtExpirationMinutes` | int | 60 | Expiración de tokens JWT en minutos |
| `JwtIssuer` | string | "FastApi_NetCore" | Issuer del token (quemado en el token) |
| `JwtAudience` | string | "FastApi_NetCore" | Audience del token |

### 🔄 Refresh Token Settings
| Campo | Tipo | Default | Descripción |
|-------|------|---------|-------------|
| `RefreshTokenExpirationDays` | int | 30 | Días hasta expiración del refresh token |
| `AllowMultipleRefreshTokens` | bool | false | Permitir múltiples refresh tokens activos por usuario |
| `EnableRefreshTokenRotation` | bool | true | Rotación automática de refresh tokens (invalidar antiguo al usar) |

### 🗝️ API Key Settings
| Campo | Tipo | Default | Descripción |
|-------|------|---------|-------------|
| `ApiKeyExpirationDays` | int | 365 | Expiración de API keys en días |
| `MaxApiKeysPerUser` | int | 10 | Keys máximas por usuario |
| `ApiKeyPrefix` | string | "fapi_" | Prefijo para identificar keys generadas |

### 🔐 Security Settings
| Campo | Tipo | Default | Descripción |
|-------|------|---------|-------------|
| `TokenExpirationWarningMinutes` | int | 10 | Minutos antes de expirar para mostrar warning |
| `EnableDetailedAuthLogging` | bool | true | Logging detallado de auth |

### 🚦 Rate Limiting Auth Endpoints
| Campo | Tipo | Default | Descripción |
|-------|------|---------|-------------|
| `LoginAttemptsPerMinute` | int | 10 | Intentos de login por IP por minuto |
| `ApiKeyGenerationPerDay` | int | 5 | Generaciones de API key por usuario por día |
| `TokenRefreshPerMinute` | int | 5 | Refresh de tokens por usuario por minuto |

### 🗄️ Persistence
| Campo | Tipo | Default | Descripción |
|-------|------|---------|-------------|
| `StorageType` | string | "InMemory" | Tipo: `InMemory`, `Database`, `Redis` |
| `ConnectionString` | string | - | Cadena de conexión para almacenamiento externo |
| `CleanupExpiredTokensDays` | int | 7 | Limpieza de tokens expirados cada N días |

### 🌐 CORS
| Campo | Tipo | Default | Descripción |
|-------|------|---------|-------------|
| `AllowedOrigins` | string[] | - | Orígenes permitidos para auth (ej: `http://localhost:3000`) |
| `EnableExternalTokenValidation` | bool | true | Habilita endpoints de validación externa |

### 📊 Monitoring
| Campo | Tipo | Default | Descripción |
|-------|------|---------|-------------|
| `EnableAuthMetrics` | bool | true | Habilita métricas de autenticación |
| `EnableSecurityAlerts` | bool | true | Habilita alertas por intentos sospechosos |

---

## 7. 📦 **PartitioningConfig** - Particionamiento de Requests

### Propósito
Sistema de particionamiento de alta concurrencia para distribuir requests entre threads/processores con prioridades (High/Normal/Low) y session affinity.

### Campos

| Campo | Tipo | Default | Descripción |
|-------|------|---------|-------------|
| `BasePartitions` | int | 0 | Particiones base (0 = auto según CPU) |
| `MinPartitions` | int | 4 | Mínimo de particiones |
| `MaxPartitions` | int | 32 | Máximo de particiones |
| `MaxQueueDepthPerPartition` | int | 2000 | Cola máxima por partición |
| `PartitionBufferSize` | int | 1000 | Tamaño del buffer interno |
| `RequestTimeoutSeconds` | int | 15 | Timeout de request |
| `ProcessingTimeoutSeconds` | int | 30 | Timeout de procesamiento |
| `ShutdownTimeoutSeconds` | int | 10 | Timeout para apagado graceful |
| `PriorityLevels` | int | 3 | Niveles de prioridad (High, Normal, Low) |
| `EnablePriorityFallback` | bool | true | Caer a prioridad menor si la alta está llena |
| `PriorityTimeouts.High/Normal/Low` | int | 5/15/30 | Timeouts por nivel de prioridad |
| `EnableProcessingLogs` | bool | false | Log detallado de procesamiento |
| `EnableDetailedMetrics` | bool | true | Métricas detalladas |
| `LogPartitionDistribution` | bool | true | Log de distribución entre particiones |

### Session Affinity
| Campo | Tipo | Default | Descripción |
|-------|------|---------|-------------|
| `EnableSessionAffinity` | bool | true | Afinidad de sesión para mantener orden |
| `SessionAffinityMethods` | string[] | - | Métodos: Authorization, SessionId, ClientIP |
| `SessionExpirationMinutes` | int | 30 | Expiración de sesión |

---

## 8. ⚖️ **LoadBalancingConfig** - Balanceo de Carga

### Propósito
Estrategias de balanceo de carga con circuit breaker y selección inteligente de workers (LeastBusy, RoundRobin, Weighted).

### Campos

| Campo | Tipo | Default | Descripción |
|-------|------|---------|-------------|
| `PrimaryStrategy` | string | "LeastBusy" | Estrategia principal: `LeastBusy`, `RoundRobin`, `Weighted` |
| `FallbackStrategy` | string | "RoundRobin" | Estrategia de fallback |
| `EmergencyFallbackEnabled` | bool | true | Usar fallback en emergencias |
| `WorkerHealthCheckIntervalSeconds` | int | 30 | Intervalo de health check |
| `HealthCheckTimeoutSeconds` | int | 5 | Timeout del health check |
| `CapacityThresholdPercentage` | int | 80 | % de capacidad para considerar worker ocupado |
| `OverloadThresholdPercentage` | int | 95 | % para considerar worker en overload |

### Circuit Breaker
| Campo | Tipo | Default | Descripción |
|-------|------|---------|-------------|
| `ErrorThresholdPercentage` | int | 25 | % de errores para abrir circuit |
| `MinimumRequestsInPeriod` | int | 10 | Mínimo requests para evaluar |
| `CircuitOpenDurationSeconds` | int | 30 | Tiempo con circuit abierto |
| `HalfOpenMaxRequests` | int | 5 | Requests permitidos en estado half-open |
| `EnableAutoRecovery` | bool | true | Recuperación automática |
| `RecoveryTestIntervalSeconds` | int | 15 | Intervalo de test en recovery |

### Worker Selection
| Campo | Tipo | Default | Descripción |
|-------|------|---------|-------------|
| `MaxErrorRatePercentage` | int | 15 | Máxima tasa de errores aceptable |
| `ExcludeUnhealthyWorkers` | bool | true | Excluir workers unhealthy |
| `PreferLowLatencyWorkers` | bool | true | Preferir workers de baja latencia |
| `WeightByResponseTime` | bool | false | Ponderar por tiempo de respuesta |

---

## 9. 🚀 **ChannelsConfig** - Canales de Procesamiento

### Propósito
Configuración de canales (`System.Threading.Channels`) para procesamiento asíncrono de alta velocidad con backpressure y batch adaptativo.

### Campos

| Campo | Tipo | Default | Descripción |
|-------|------|---------|-------------|
| `BoundedChannelOptions.FullMode` | string | "Wait" | Modo cuando está lleno: `Wait`, `DropOldest`, `DropNewest` |
| `BoundedChannelOptions.SingleReader` | bool | true | Un solo lector |
| `BoundedChannelOptions.SingleWriter` | bool | false | Múltiples escritores |
| `ChannelCapacities` | int[] | [3000,2000,1000] | Capacidades por nivel de prioridad |
| `DefaultChannelCapacity` | int | 2000 | Capacidad por defecto |
| `MaxChannelCapacity` | int | 5000 | Capacidad máxima |
| `BatchSizes` | int[] | [5,15,30] | Tamaños de batch por prioridad |
| `WriteTimeoutMilliseconds` | int | 200 | Timeout de escritura |
| `ReadTimeoutMilliseconds` | int | 1000 | Timeout de lectura |
| `ProcessingBatchSize` | int | 10 | Tamaño de batch de procesamiento |
| `EnableBackpressure` | bool | true | Habilita backpressure cuando está lleno |
| `BackpressureThresholdPercentage` | int | 90 | % para activar backpressure |

### Backpressure y Flow Control
| Campo | Tipo | Default | Descripción |
|-------|------|---------|-------------|
| `FlowControlWindowSize` | int | 100 | Ventana de control de flujo |
| `AdaptiveBatchSizing` | bool | true | Ajuste automático de batch |
| `MaxConcurrentReaders` | int | 1 | Lectores concurrentes máximos |
| `MaxConcurrentWriters` | int | 0 | Escritores concurrentes (0 = ilimitado) |
| `ThreadSafetyLevel` | string | "Full" | Nivel de thread-safety |

### Monitoring
| Campo | Tipo | Default | Descripción |
|-------|------|---------|-------------|
| `EnableChannelMetrics` | bool | true | Métricas de canales |
| `TrackQueueDepth` | bool | true | Track profundidad de cola |
| `TrackProcessingLatency` | bool | true | Track latencia de procesamiento |
| `AlertOnHighQueueDepth` | bool | true | Alerta cuando cola alta |
| `QueueDepthAlertThreshold` | int | 1500 | Threshold de alerta |
| `ChannelStatisticsIntervalSeconds` | int | 30 | Intervalo de estadísticas |
| `AutoAdjustCapacity` | bool | false | Ajuste automático de capacidad |
| `GracefulShutdownTimeoutSeconds` | int | 10 | Timeout para apagado graceful |

---

## 10. 🎛️ **PerformanceProfiles** - Perfiles de Rendimiento

### Propósito
Perfiles de configuración preoptimizados para diferentes entornos de ejecución (Development, Testing, Production, HighLoad).

### Perfiles Disponibles

| Perfil | Uso Recomendado |
|--------|----------------|
| `Development` | Desarrollo local - más logging, menor throughput |
| `Testing` | Tests automatizados - balanceado |
| `Production` | Producción - alto throughput, logging mínimo |
| `HighLoad` | Carga extrema - máxima capacidad |
| `Cloudflare` | Cloudflare Proxy/Tunnel - keep-alive optimizado para WS/SSE |

### Desarrollo (Development)
```json
"Development": {
  "PartitioningConfig": {
    "BasePartitions": 2,
    "MaxQueueDepthPerPartition": 500,
    "EnableProcessingLogs": true,
    "EnableDetailedMetrics": true
  },
  "LoadBalancingConfig": {
    "CircuitBreaker": { "ErrorThresholdPercentage": 50 },
    "EnableLoadBalancingMetrics": true,
    "LogLoadBalancingDecisions": true
  },
  "ChannelsConfig": {
    "ChannelCapacities": [1000, 750, 500],
    "EnableChannelDiagnostics": true,
    "EnableChannelMetrics": true
  }
}
```

### Producción (Production)
```json
"Production": {
  "PartitioningConfig": {
    "BasePartitions": 0,
    "MaxQueueDepthPerPartition": 3000,
    "EnableProcessingLogs": false,
    "EnableDetailedMetrics": true
  },
  "LoadBalancingConfig": {
    "CircuitBreaker": { "ErrorThresholdPercentage": 15 },
    "EnableLoadBalancingMetrics": false,
    "LogLoadBalancingDecisions": false
  },
  "ChannelsConfig": {
    "ChannelCapacities": [5000, 3000, 2000],
    "EnableChannelDiagnostics": false,
    "EnableChannelMetrics": true
  }
}
```

### HighLoad (Carga Extrema)
```json
"HighLoad": {
  "PartitioningConfig": {
    "BasePartitions": 0,
    "MaxQueueDepthPerPartition": 5000,
    "EnableProcessingLogs": false,
    "EnableDetailedMetrics": false,
    "RequestTimeoutSeconds": 10
  },
  "LoadBalancingConfig": {
    "CapacityThresholdPercentage": 70,
    "CircuitBreaker": { "ErrorThresholdPercentage": 10 },
    "EnableLoadBalancingMetrics": false,
    "WorkerHealthCheckIntervalSeconds": 60
  },
  "ChannelsConfig": {
    "ChannelCapacities": [8000, 5000, 3000],
    "BatchSizes": [20, 50, 100],
    "EnableChannelMetrics": false,
    "WriteTimeoutMilliseconds": 100
  }
}
```

### Cloudflare (Cloudflare Proxy/Tunnel)
```json
"Cloudflare": {
  "PartitioningConfig": {
    "BasePartitions": 0,
    "MaxQueueDepthPerPartition": 3000,
    "EnableProcessingLogs": false,
    "EnableDetailedMetrics": true,
    "RequestTimeoutSeconds": 100
  },
  "LoadBalancingConfig": {
    "CapacityThresholdPercentage": 80,
    "CircuitBreaker": { "ErrorThresholdPercentage": 20 },
    "EnableLoadBalancingMetrics": true,
    "LogLoadBalancingDecisions": false,
    "WorkerHealthCheckIntervalSeconds": 30
  },
  "ChannelsConfig": {
    "ChannelCapacities": [4000, 2500, 1500],
    "EnableChannelDiagnostics": false,
    "EnableChannelMetrics": true,
    "WriteTimeoutMilliseconds": 300,
    "ReadTimeoutMilliseconds": 1500
  }
}
```

### Activación de Perfil
```json
"ActivePerformanceProfile": "Development"
```
 Puede ser sobreescrito por variable de entorno: `ACTIVE_PERFORMANCE_PROFILE=Production`

---

## 11. 🗄️ **ConnectionStrings** - Cadenas de Conexión

### Propósito
Cadenas de conexión a bases de datos y servicios externos.

```json
"ConnectionStrings": {
  "DefaultConnection": "Server=localhost;Database=App;User Id=sa;Password=Password123;"
}
```

---

## 12. 🏢 **TenantConfig** - Multi-Tenant

### Propósito
Soporte para múltiples tenants con configuración aislada y connection strings separadas.

### Campos

| Campo | Tipo | Default | Descripción |
|-------|------|---------|-------------|
| `Enabled` | bool | false | Habilitar multi-tenant |
| `Mode` | string | "UserGlobalWithTenantId" | Modo de identificación |
| `DefaultTenantId` | string | "default" | Tenant por defecto si no se identifica |
| `AllowFallback` | bool | true | Permitir fallback al tenant default |

### Estrategias de Identificación

| Estrategia | Campo | Descripción |
|-----------|-------|-------------|
| `ApiKey` | - | Por API key (Priority 1) |
| `Header` | HeaderName | Por header `X-Tenant-Id` (Priority 2) |
| `Subdomain` | - | Por subdominio (Priority 3) |

### Ejemplo de Tenants
```json
"Tenants": {
  "tenant_a": {
    "Id": "tenant_a",
    "Name": "Tenant A",
    "ConnectionString": "Server=localhost;Database=TenantA;User Id=sa;Password=Password123;",
    "Config": {
      "RateLimit": 500,
      "MaxConnections": 1000
    },
    "Enabled": true
  }
}
```

---

## 13. 🔌 **StreamingConfig** - WebSocket & SSE

> **Nota**: Los valores de `StreamingConfig` son límites globales. Los handlers pueden tener límites más restrictivos vía atributos `[StreamingOptions]`.

### Propósito
Configuración de conexiones en tiempo real (WebSocket y Server-Sent Events).

### Configuración General
| Campo | Tipo | Default | Descripción |
|-------|------|---------|-------------|
| `Enabled` | bool | true | Habilitar streaming |

### WebSocket
| Campo | Tipo | Default | Descripción |
|-------|------|---------|-------------|
| `Enabled` | bool | true | Habilitar WebSocket |
| `MaxConnectionsPerTenant` | int | 100 | Conexiones máximas por tenant |
| `MaxFrameSize` | int | 65536 | Tamaño máximo de frame (64KB) |
| `PingIntervalSeconds` | int | 30 | Intervalo de ping/pong para mantener conexión |
| `ValidateOrigin` | bool | true | Validar origen de conexiones |
| `AllowCrossSite` | bool | false | Permitir conexiones cross-site |

### SSE (Server-Sent Events)
| Campo | Tipo | Default | Descripción |
|-------|------|---------|-------------|
| `Enabled` | bool | true | Habilitar SSE |
| `MaxConnectionsPerTenant` | int | 500 | Conexiones máximas por tenant |
| `KeepAliveSeconds` | int | 15 | Intervalo de keep-alive |
| `BufferSize` | int | 8192 | Tamaño del buffer (8KB) |
| `ReconnectDelaySeconds` | int | 3 | Delay para reconnect automático |

---

## 14. 🔴 **RedisConfig** - Cache Distribuido (Opcional)

> **📌 Opcional**: Esta integración está deshabilitada por defecto. Habilítala solo si necesitas distribuir el streaming entre múltiples instancias usando Redis.

### Propósito
Integración con Redis para streaming distribuido y caché entre instancias.

### Campos

| Campo | Tipo | Default | Descripción |
|-------|------|---------|-------------|
| `Enabled` | bool | false | Habilitar Redis |
| `ConnectionString` | string | "localhost:6379" | Host y puerto de Redis |
| `Password` | string | null | Contraseña de Redis |
| `DefaultDatabase` | int | 0 | Base de datos por defecto |
| `ConnectTimeoutMs` | int | 5000 | Timeout de conexión |
| `SyncTimeoutMs` | int | 5000 | Timeout de operaciones sync |
| `ReconnectRetryDelayMs` | int | 1000 | Delay entre intentos de reconexión |
| `MaxReconnectAttempts` | int | 3 | Intentos máximos de reconexión |
| `AbortOnConnectFail` | bool | false | Abortar si falla conexión inicial |
| `AllowAdmin` | bool | false | Habilitar comandos admin |

---

## 📁 Estructura de Archivos

```
FastApi NetCore/
├── appsettings.json              # Archivo de configuración maestro
├── doc/
│   └── CONFIGURATION.md          # Esta documentación
├── Core/
│   └── Configuration/
│       ├── ServerConfig.cs       # Mapeo de ServerConfig
│       ├── RateLimitConfig.cs    # Mapeo de RateLimitConfig
│       ├── CredentialConfig.cs    # Mapeo de CredentialConfig
│       ├── StreamingConfig.cs     # Mapeo de StreamingConfig
│       └── ...                   # Otras configuraciones
└── bin/
    └── Debug/
        └── net8.0/
            └── appsettings.json  # Copiado automáticamente al build
```

---

## 15. 🌐 **CloudflareStreamingConfig** - Optimizado para Cloudflare Proxy/Tunnel

### Propósito
Configuración especializada para mantener conexiones WebSocket, SSE y gRPC persistentes detrás de Cloudflare Proxy y Cloudflare Tunnel. Basada en [Guia_KeepAlive_Cloudflare_WS_SSE_gRPC_TCP.docx](file:///C:/Users/Carlos%20Ivan/Desktop/ws/Guia_KeepAlive_Cloudflare_WS_SSE_gRPC_TCP.docx).

### Valores Críticos de Cloudflare
| Timeout | Valor | Referencia |
|--------|-------|------------|
| Proxy Read Timeout | 100s (HTTP/2), 120s (general) | Error 524 |
| Proxy Idle Timeout | 900s (fijo) | CF-1 |
| TCP Keep-Alive Interval | 30s | Cloudflare→origin |
| WebSocket Idle Cutoff | ~100s | Comportamiento reportado |

> **⚠️ Regla**: Heartbeats deben ser **< 100s** (recomendado: 30-45s)

### CloudflareStreamingConfig
| Campo | Tipo | Valor Cloudflare | Descripción |
|-------|------|------------------|-------------|
| `WebSocket.PingIntervalSeconds` | int | **30** | PING cada 30s < 100s timeout |
| `SSE.KeepAliveSeconds` | int | **15** | Comentarios `: heartbeat` cada 15s |
| `Grpc.KeepAlivePingDelaySeconds` | int | **45** | HTTP/2 PING cada 45s |
| `Tcp.KeepAliveSeconds` | int | **30** | TCP keep-alive del SO |

### Cloudflare Tunnel (cloudflared config.yml)
```yaml
# Parameters para originRequest en cloudflared
originRequest:
  keepAliveTimeout: 15m    # Default 1m30s
  keepAliveConnections: 200 # Default 100
  tcpKeepAlive: 30s        # Default 30s
```

### Activar Perfil Cloudflare
```json
{
  "ActivePerformanceProfile": "Cloudflare"
}
```

### Referencias
- CF-1: [Cloudflare Connection Limits](https://developers.cloudflare.com/fundamentals/reference/connection-limits/)
- CF-2: [Cloudflare HTTP/2 to Origin](https://developers.cloudflare.com/speed/optimization/protocol/http2-to-origin/)
- CF-3: [Cloudflare Error 524](https://developers.cloudflare.com/support/troubleshooting/http-status-codes/cloudflare-5xx-errors/error-524/)
- CF-4: [Cloudflare Tunnel Origin Parameters](https://developers.cloudflare.com/cloudflare-one/networks/connectors/cloudflare-tunnel/configure-tunnels/cloudflared-parameters/origin-parameters/)
- WS-1: [websocket.org Cloudflare Guide](https://websocket.org/guides/infrastructure/cloudflare/)

---

## 🔧 Uso de Configuración en Código

### Lectura de Configuración
```csharp
// Via IOptions<T> en DI
services.Configure<ServerConfig>(_configuration.GetSection("ServerConfig"));

// Via ConfigurationManager
var serverConfig = configurationManager.GetServerConfig();

// Directamente del archivo
var httpPrefix = serverConfig.HttpPrefix;
```

### Override por Variables de Entorno
Todas las configuraciones pueden ser sobreescritas por variables de entorno:
```bash
set ASPNETCORE_ENVIRONMENT=Production
set ServerConfig__IsProduction=true
```

---

## 📝 Notas Importantes

1. **Seguridad:** No commitear `appsettings.json` con secretos reales en repos públicos
2. **Desarrollo:** Usar `IsProduction: false` para autenticación simplificada
3. **Producción:** Configurar `JwtSecretKey` segura y `IsProduction: true`
4. **Streaming:** Los valores de `StreamingConfig` son límites globales, los handlers pueden tener límites más restrictive via atributos
