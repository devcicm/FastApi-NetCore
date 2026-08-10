using FastApi_NetCore.Core.Extensions;
using FastApi_NetCore.Core.Interfaces;
using Microsoft.Extensions.Options;
using System;
using System.Net;
using System.Threading.Tasks;

namespace FastApi_NetCore.Core.Handlers
{
    /// <summary>
    /// Base class for all API handlers - Centralizes common functionality
    /// Eliminates 80% of repetitive code across 40+ handler methods
    /// </summary>
    public class BaseApiHandler
    {
        private readonly IHttpResponseHandler _responseHandler;
        private readonly ILoggerService _logger;
        private readonly IOptions<ServerConfig> _config;

        public BaseApiHandler(
            IHttpResponseHandler responseHandler,
            ILoggerService logger,
            IOptions<ServerConfig> config)
        {
            _responseHandler = responseHandler;
            _logger = logger;
            _config = config;
        }

        /// <summary>
        /// Centralized response sending - replaces 40+ identical code blocks
        /// </summary>
        public async Task SendResponseAsync<T>(HttpListenerContext context, T data,
            string message = null, string description = null, bool includeMetadata = true)
        {
            var response = includeMetadata
                ? CreateStandardResponse(data, message, description, context)
                : (object)data;

            await _responseHandler.SendAsync(context, response, true);
        }

        /// <summary>
        /// Centralized error response - consistent error handling
        /// </summary>
        public async Task SendErrorAsync(HttpListenerContext context, string message,
            HttpStatusCode statusCode = HttpStatusCode.BadRequest)
        {
            await _responseHandler.SendErrorAsync(context, message, statusCode);
        }

        /// <summary>
        /// Standard response structure - centralized format control
        /// Changes here affect ALL responses (vs 40+ individual changes)
        /// </summary>
        public object CreateStandardResponse<T>(T data, string message, string description,
            HttpListenerContext context)
        {
            return new
            {
                Message = message,
                Description = description,
                Data = data,
                ServerTime = DateTime.UtcNow,
                RequestInfo = ExtractRequestInfo(context),
                Security = ExtractSecurityInfo(context),
                Timestamp = DateTime.UtcNow
            };
        }

        /// <summary>
        /// Centralized request info extraction
        /// </summary>
        public object ExtractRequestInfo(HttpListenerContext context)
        {
            return new
            {
                Method = context.Request.HttpMethod,
                Path = context.Request.Url?.AbsolutePath,
                ClientIP = context.Request.RemoteEndPoint?.Address?.ToString(),
                UserAgent = context.Request.UserAgent
            };
        }

        /// <summary>
        /// Centralized security info extraction
        /// </summary>
        public object ExtractSecurityInfo(HttpListenerContext context)
        {
            // Extract security attributes from the route
            var authAttr = context.GetFeature<Core.Attributes.AuthorizeAttribute>();
            var rateLimitAttr = context.GetFeature<Core.Attributes.RateLimitAttribute>();

            return new
            {
                AuthRequired = authAttr != null ? $"{authAttr.Type} + Roles=[{authAttr.Roles}]" : "None",
                RateLimit = rateLimitAttr != null
                    ? $"{rateLimitAttr.RequestLimit} requests per {rateLimitAttr.TimeWindowSeconds} seconds"
                    : "Default rate limit applies",
                PolicyApplied = authAttr == null ? "Public endpoint - no authentication required" : "Authentication required"
            };
        }

        /// <summary>
        /// Centralized try-catch wrapper for handlers
        /// </summary>
        public async Task ExecuteWithErrorHandling(HttpListenerContext context,
            Func<Task> operation, string operationName = "Handler operation")
        {
            try
            {
                await operation();
            }
            catch (ArgumentException ex)
            {
                _logger.LogWarning($"[{operationName}] Validation error: {ex.Message}");
                await SendErrorAsync(context, ex.Message, HttpStatusCode.BadRequest);
            }
            catch (UnauthorizedAccessException ex)
            {
                _logger.LogWarning($"[{operationName}] Unauthorized access: {ex.Message}");
                await SendErrorAsync(context, "Unauthorized access", HttpStatusCode.Unauthorized);
            }
            catch (Exception ex)
            {
                _logger.LogError($"[{operationName}] Unexpected error: {ex}");
                await SendErrorAsync(context, "Internal server error", HttpStatusCode.InternalServerError);
            }
        }

        /// <summary>
        /// Helper for logging handler execution
        /// </summary>
        public void LogHandlerExecution(string handlerName, HttpListenerContext context)
        {
            if (_config.Value.EnableDetailedLogging)
            {
                _logger.LogInformation($"[HANDLER] Executing {handlerName} for {context.Request.HttpMethod} {context.Request.Url?.AbsolutePath}");
            }
        }
    }
}
