using Microsoft.CodeAnalysis;

namespace FastApi_NetCore.RoslynAnalyzers.Common
{
    /// <summary>
    /// Descriptores de diagnóstico centralizados para todos los analizadores Roslyn
    /// </summary>
    public static class DiagnosticDescriptors
    {
        // ===================================
        // 🔐 GLOBAL POLICY VALIDATION
        // ===================================

        /// <summary>
        /// FAPI001: Conflicto de atributos [Authorize] entre clase y método
        /// </summary>
        public static readonly DiagnosticDescriptor AuthorizeConflictRule = new DiagnosticDescriptor(
            id: "FAPI001",
            title: "Global Policy Violation: Duplicate Authorization Attribute",
            messageFormat: "Method '{0}' cannot have [Authorize] attribute because class '{1}' already defines a GLOBAL authorization policy. Remove method-level [Authorize] or move to a different handler class.",
            category: "Security",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: "When a class has [Authorize] attribute, it defines a GLOBAL policy for ALL methods. Individual methods cannot have [Authorize] attributes in this case.",
            helpLinkUri: "https://github.com/your-repo/docs/analyzers/FAPI001");

        /// <summary>
        /// FAPI002: Conflicto de atributos [RateLimit] entre clase y método
        /// </summary>
        public static readonly DiagnosticDescriptor RateLimitConflictRule = new DiagnosticDescriptor(
            id: "FAPI002", 
            title: "Global Policy Violation: Duplicate RateLimit Attribute",
            messageFormat: "Method '{0}' cannot have [RateLimit] attribute because class '{1}' already defines a GLOBAL rate limiting policy. Remove method-level [RateLimit] or move to a different handler class.",
            category: "Security",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: "When a class has [RateLimit] attribute, it defines a GLOBAL policy for ALL methods. Individual methods cannot have [RateLimit] attributes in this case.",
            helpLinkUri: "https://github.com/your-repo/docs/analyzers/FAPI002");

        /// <summary>
        /// FAPI003: Conflicto de atributos [IpRange] entre clase y método
        /// </summary>
        public static readonly DiagnosticDescriptor IpRangeConflictRule = new DiagnosticDescriptor(
            id: "FAPI003",
            title: "Global Policy Violation: Duplicate IpRange Attribute", 
            messageFormat: "Method '{0}' cannot have [IpRange] attribute because class '{1}' already defines a GLOBAL IP restriction policy. Remove method-level [IpRange] or move to a different handler class.",
            category: "Security",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: "When a class has [IpRange] attribute, it defines a GLOBAL policy for ALL methods. Individual methods cannot have [IpRange] attributes in this case.",
            helpLinkUri: "https://github.com/your-repo/docs/analyzers/FAPI003");

        /// <summary>
        /// FAPI004: Información sobre políticas globales aplicadas
        /// </summary>
        public static readonly DiagnosticDescriptor GlobalPolicyInfoRule = new DiagnosticDescriptor(
            id: "FAPI004",
            title: "Global Policy Applied",
            messageFormat: "Method '{0}' inherits GLOBAL policies from class '{1}': {2}",
            category: "Information", 
            defaultSeverity: DiagnosticSeverity.Info,
            isEnabledByDefault: true,
            description: "This method inherits security policies from its containing class.",
            helpLinkUri: "https://github.com/your-repo/docs/analyzers/FAPI004");

        // ===================================
        // 🚀 PERFORMANCE ANALYZERS (Future)
        // ===================================

        /// <summary>
        /// FAPI100: Middleware order performance warning
        /// </summary>
        public static readonly DiagnosticDescriptor MiddlewareOrderRule = new DiagnosticDescriptor(
            id: "FAPI100",
            title: "Middleware Order Performance Warning",
            messageFormat: "Middleware '{0}' should be ordered before '{1}' for better performance",
            category: "Performance",
            defaultSeverity: DiagnosticSeverity.Warning,
            isEnabledByDefault: false,
            description: "The order of middleware affects performance. Early-exit middlewares should be placed first.");

        // ===================================
        // 🎮 STREAMING HANDLER VALIDATION
        // ===================================

        /// <summary>
        /// FAPI005: WebSocket handler must inherit BaseStreamingHandler
        /// </summary>
        public static readonly DiagnosticDescriptor WebSocketRequiresBaseHandlerRule = new DiagnosticDescriptor(
            id: "FAPI005",
            title: "WebSocket Handler Must Inherit BaseStreamingHandler",
            messageFormat: "Class '{0}' with [WebSocket] attribute must inherit from BaseStreamingHandler",
            category: "Streaming",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: "Classes marked with [WebSocket] attribute must inherit from BaseStreamingHandler to properly handle WebSocket connections.",
            helpLinkUri: "https://github.com/your-repo/docs/analyzers/FAPI005");

        /// <summary>
        /// FAPI006: SSE handler must inherit BaseStreamingHandler
        /// </summary>
        public static readonly DiagnosticDescriptor SseRequiresBaseHandlerRule = new DiagnosticDescriptor(
            id: "FAPI006",
            title: "SSE Handler Must Inherit BaseStreamingHandler",
            messageFormat: "Class '{0}' with [Sse] attribute must inherit from BaseStreamingHandler",
            category: "Streaming",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: "Classes marked with [Sse] attribute must inherit from BaseStreamingHandler to properly handle SSE connections.",
            helpLinkUri: "https://github.com/your-repo/docs/analyzers/FAPI006");

        /// <summary>
        /// FAPI007: Cannot have both WebSocket and SSE on same class
        /// </summary>
        public static readonly DiagnosticDescriptor CannotHaveBothWebSocketAndSseRule = new DiagnosticDescriptor(
            id: "FAPI007",
            title: "Cannot Have Both WebSocket and SSE Attributes",
            messageFormat: "Class '{0}' cannot have both [WebSocket] and [Sse] attributes. Use separate handler classes.",
            category: "Streaming",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: "A class cannot be both a WebSocket handler and an SSE handler. Create separate handler classes.",
            helpLinkUri: "https://github.com/your-repo/docs/analyzers/FAPI007");

        /// <summary>
        /// FAPI008: StreamingOptions requires WebSocket or SSE
        /// </summary>
        public static readonly DiagnosticDescriptor StreamingOptionsRequiresStreamingTypeRule = new DiagnosticDescriptor(
            id: "FAPI008",
            title: "StreamingOptions Requires WebSocket or SSE",
            messageFormat: "Class '{0}' has [StreamingOptions] but no [WebSocket] or [Sse] attribute",
            category: "Streaming",
            defaultSeverity: DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            description: "[StreamingOptions] attribute is only meaningful when combined with [WebSocket] or [Sse] attributes.",
            helpLinkUri: "https://github.com/your-repo/docs/analyzers/FAPI008");

        /// <summary>
        /// FAPI009: Path must start with slash
        /// </summary>
        public static readonly DiagnosticDescriptor PathMustStartWithSlashRule = new DiagnosticDescriptor(
            id: "FAPI009",
            title: "Path Must Start With Slash",
            messageFormat: "Path '{0}' in {1} attribute must start with '/'",
            category: "Routing",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: "All route paths must start with a forward slash ('/') to ensure proper routing.",
            helpLinkUri: "https://github.com/your-repo/docs/analyzers/FAPI009");

        /// <summary>
        /// FAPI010: Path cannot have double slashes
        /// </summary>
        public static readonly DiagnosticDescriptor PathCannotHaveDoubleSlashesRule = new DiagnosticDescriptor(
            id: "FAPI010",
            title: "Path Cannot Have Double Slashes",
            messageFormat: "Path '{0}' in {1} attribute contains '//' which is invalid",
            category: "Routing",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: "Route paths cannot contain double slashes ('//') as this causes routing issues.",
            helpLinkUri: "https://github.com/your-repo/docs/analyzers/FAPI010");

        /// <summary>
        /// FAPI011: Path cannot have spaces
        /// </summary>
        public static readonly DiagnosticDescriptor PathCannotHaveSpacesRule = new DiagnosticDescriptor(
            id: "FAPI011",
            title: "Path Cannot Have Spaces",
            messageFormat: "Path '{0}' in {1} attribute contains spaces which is invalid",
            category: "Routing",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: "Route paths cannot contain spaces as this causes routing issues.",
            helpLinkUri: "https://github.com/your-repo/docs/analyzers/FAPI011");

        /// <summary>
        /// FAPI012: Abstract class cannot have streaming attributes
        /// </summary>
        public static readonly DiagnosticDescriptor AbstractCannotHaveStreamingAttributesRule = new DiagnosticDescriptor(
            id: "FAPI012",
            title: "Abstract Class Cannot Have Streaming Attributes",
            messageFormat: "Abstract class '{0}' cannot have [WebSocket] or [Sse] attributes as it cannot be instantiated",
            category: "Streaming",
            defaultSeverity: DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            description: "Abstract classes cannot be instantiated and therefore cannot serve as streaming handlers.",
            helpLinkUri: "https://github.com/your-repo/docs/analyzers/FAPI012");

        /// <summary>
        /// FAPI013: RouteConfiguration must return Task
        /// </summary>
        public static readonly DiagnosticDescriptor RouteConfigurationMustReturnTaskRule = new DiagnosticDescriptor(
            id: "FAPI013",
            title: "RouteConfiguration Method Must Return Task",
            messageFormat: "Method '{0}' with [RouteConfiguration] must return Task or Task<T>",
            category: "Routing",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: "Methods marked with [RouteConfiguration] must return Task to support async processing.",
            helpLinkUri: "https://github.com/your-repo/docs/analyzers/FAPI013");

        /// <summary>
        /// FAPI014: RouteConfiguration wrong parameters
        /// </summary>
        public static readonly DiagnosticDescriptor RouteConfigurationWrongParametersRule = new DiagnosticDescriptor(
            id: "FAPI014",
            title: "RouteConfiguration Method Has Wrong Parameters",
            messageFormat: "Method '{0}' with [RouteConfiguration] must have exactly 1 parameter of type HttpListenerContext",
            category: "Routing",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: "Methods marked with [RouteConfiguration] must accept exactly one HttpListenerContext parameter.",
            helpLinkUri: "https://github.com/your-repo/docs/analyzers/FAPI014");

        /// <summary>
        /// FAPI015: RouteConfiguration cannot be static
        /// </summary>
        public static readonly DiagnosticDescriptor RouteConfigurationCannotBeStaticRule = new DiagnosticDescriptor(
            id: "FAPI015",
            title: "RouteConfiguration Method Cannot Be Static",
            messageFormat: "Method '{0}' with [RouteConfiguration] cannot be static",
            category: "Routing",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: "Methods marked with [RouteConfiguration] cannot be static as they need instance context.",
            helpLinkUri: "https://github.com/your-repo/docs/analyzers/FAPI015");

        /// <summary>
        /// FAPI030: Streaming handler has no override methods
        /// </summary>
        public static readonly DiagnosticDescriptor StreamingHandlerHasNoOverrideMethodsRule = new DiagnosticDescriptor(
            id: "FAPI030",
            title: "Streaming Handler Has No Override Methods",
            messageFormat: "Class '{0}' has [WebSocket] or [Sse] but no methods override BaseStreamingHandler virtual methods",
            category: "Streaming",
            defaultSeverity: DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            description: "Streaming handlers should override OnConnectedAsync, OnMessageReceivedAsync, or other virtual methods to handle connections.",
            helpLinkUri: "https://github.com/your-repo/docs/analyzers/FAPI030");

        /// <summary>
        /// FAPI031: Policy attribute but no routes
        /// </summary>
        public static readonly DiagnosticDescriptor PolicyAttributeButNoRoutesRule = new DiagnosticDescriptor(
            id: "FAPI031",
            title: "Policy Attribute But No Route Methods",
            messageFormat: "Class '{0}' has policy attributes but no methods with [RouteConfiguration]",
            category: "Security",
            defaultSeverity: DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            description: "Policy attributes on a class without any route methods are meaningless.",
            helpLinkUri: "https://github.com/your-repo/docs/analyzers/FAPI031");

        // ===================================
        // 🔒 INTERNAL ENFORCEMENT
        // ===================================

        /// <summary>
        /// FAPI040: Handler class must be internal
        /// </summary>
        public static readonly DiagnosticDescriptor HandlerClassMustBeInternalRule = new DiagnosticDescriptor(
            id: "FAPI040",
            title: "Handler Class Must Be Internal",
            messageFormat: "Handler class '{0}' must be 'internal', not 'public'. Handlers are implementation details.",
            category: "Design",
            defaultSeverity: DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            description: "Handler classes should be 'internal' to maintain encapsulation. Only public contracts/interfaces should be exposed.",
            helpLinkUri: "https://github.com/your-repo/docs/analyzers/FAPI040");

        /// <summary>
        /// FAPI041: Handler method must be internal
        /// </summary>
        public static readonly DiagnosticDescriptor HandlerMethodMustBeInternalRule = new DiagnosticDescriptor(
            id: "FAPI041",
            title: "Handler Method Must Be Internal",
            messageFormat: "Handler method '{0}' must be 'internal', not 'public'. Handler methods are implementation details.",
            category: "Design",
            defaultSeverity: DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            description: "Handler methods should be 'internal' to maintain encapsulation.",
            helpLinkUri: "https://github.com/your-repo/docs/analyzers/FAPI041");

        // ===================================
        // 🏗️ ARCHITECTURE ANALYZERS (Future)
        // ===================================

        /// <summary>
        /// FAPI200: Architecture layering violation
        /// </summary>
        public static readonly DiagnosticDescriptor LayeringViolationRule = new DiagnosticDescriptor(
            id: "FAPI200",
            title: "Architecture Layer Violation",
            messageFormat: "Type '{0}' in layer '{1}' cannot reference type '{2}' in layer '{3}'",
            category: "Architecture",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: false,
            description: "Maintains architectural boundaries between layers (Core, Features, Services, Handlers).");

        // ===================================
        // 🔧 UTILITY METHODS
        // ===================================

        /// <summary>
        /// Obtiene todos los descriptores de reglas activas
        /// </summary>
        public static DiagnosticDescriptor[] GetAllActiveRules()
        {
            return new[]
            {
                AuthorizeConflictRule,
                RateLimitConflictRule,
                IpRangeConflictRule,
                GlobalPolicyInfoRule,
                WebSocketRequiresBaseHandlerRule,
                SseRequiresBaseHandlerRule,
                CannotHaveBothWebSocketAndSseRule,
                StreamingOptionsRequiresStreamingTypeRule,
                PathMustStartWithSlashRule,
                PathCannotHaveDoubleSlashesRule,
                PathCannotHaveSpacesRule,
                AbstractCannotHaveStreamingAttributesRule,
                RouteConfigurationMustReturnTaskRule,
                RouteConfigurationWrongParametersRule,
                RouteConfigurationCannotBeStaticRule,
                StreamingHandlerHasNoOverrideMethodsRule,
                PolicyAttributeButNoRoutesRule,
                HandlerClassMustBeInternalRule,
                HandlerMethodMustBeInternalRule
            };
        }

        /// <summary>
        /// Obtiene todos los descriptores de reglas de políticas globales
        /// </summary>
        public static DiagnosticDescriptor[] GetGlobalPolicyRules()
        {
            return new[]
            {
                AuthorizeConflictRule,
                RateLimitConflictRule,
                IpRangeConflictRule,
                GlobalPolicyInfoRule
            };
        }

        /// <summary>
        /// Obtiene todos los descriptores de reglas de streaming
        /// </summary>
        public static DiagnosticDescriptor[] GetStreamingRules()
        {
            return new[]
            {
                WebSocketRequiresBaseHandlerRule,
                SseRequiresBaseHandlerRule,
                CannotHaveBothWebSocketAndSseRule,
                StreamingOptionsRequiresStreamingTypeRule,
                AbstractCannotHaveStreamingAttributesRule,
                StreamingHandlerHasNoOverrideMethodsRule
            };
        }

        /// <summary>
        /// Obtiene todos los descriptores de reglas de routing
        /// </summary>
        public static DiagnosticDescriptor[] GetRoutingRules()
        {
            return new[]
            {
                PathMustStartWithSlashRule,
                PathCannotHaveDoubleSlashesRule,
                PathCannotHaveSpacesRule,
                RouteConfigurationMustReturnTaskRule,
                RouteConfigurationWrongParametersRule,
                RouteConfigurationCannotBeStaticRule
            };
        }
    }
}