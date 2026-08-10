using FastApi_NetCore.Core.Attributes;
using FastApi_NetCore.Core.Configuration;
using FastApi_NetCore.Core.Extensions;
using FastApi_NetCore.Core.Handlers;
using FastApi_NetCore.Core.Interfaces;
using Microsoft.Extensions.Options;
using System.Net;
using System.Text.Json;

namespace FastApi_NetCore.Handlers.Authentication
{
    /// <summary>
    /// Handlers para gestión de credenciales (tokens JWT, refresh tokens, API keys)
    /// </summary>
    public class CredentialManagementHandlers
    {
        private readonly DemoConfig _demoConfig;
        private readonly BaseApiHandler _baseApiHandler;
        private readonly IHttpResponseHandler _responseHandler;
        private readonly ICredentialService _credentialService;
        private readonly ILoggerService _logger;

        public CredentialManagementHandlers(
            IOptions<DemoConfig> demoConfig,
            BaseApiHandler baseApiHandler,
            IHttpResponseHandler responseHandler,
            ICredentialService credentialService,
            ILoggerService logger)
        {
            _demoConfig = demoConfig.Value;
            _baseApiHandler = baseApiHandler;
            _responseHandler = responseHandler;
            _credentialService = credentialService;
            _logger = logger;
        }

        #region Authentication Endpoints

        /// <summary>
        /// Endpoint para autenticación de usuario y generación de tokens
        /// POST /auth/login
        /// </summary>
        [RouteConfiguration("/auth/login", HttpMethodType.POST)]
        public async Task AuthenticateUser(HttpListenerContext context)
        {
            await _baseApiHandler.ExecuteWithErrorHandling(context, async () =>
            {
                // Leer datos de login
                var loginRequest = await context.GetModelAsync<LoginRequest>();

                if (loginRequest == null || string.IsNullOrEmpty(loginRequest.Username) || string.IsNullOrEmpty(loginRequest.Password))
                {
                    await _baseApiHandler.SendErrorAsync(context, "Username and password are required", HttpStatusCode.BadRequest);
                    return;
                }

                // Validar credenciales usando DemoConfig
                var user = await ValidateUserCredentials(loginRequest.Username, loginRequest.Password);
                if (user == null)
                {
                    _logger.LogWarning($"[AUTH] Failed login attempt for user: {loginRequest.Username}");
                    await _baseApiHandler.SendErrorAsync(context, "Invalid credentials", HttpStatusCode.Unauthorized);
                    return;
                }

                // Generar tokens
                var jwtToken = _credentialService.GenerateJwtToken(user.UserId, user.Roles, user.AdditionalClaims);
                var refreshToken = _credentialService.GenerateRefreshToken(user.UserId);

                var response = new AuthenticationResponse
                {
                    AccessToken = jwtToken,
                    RefreshToken = refreshToken,
                    TokenType = "Bearer",
                    ExpiresIn = 3600, // 1 hora
                    User = new UserInfo
                    {
                        UserId = user.UserId,
                        Username = user.Username,
                        Roles = user.Roles,
                        Email = user.Email
                    }
                };

                _logger.LogInformation($"[AUTH] User '{loginRequest.Username}' authenticated successfully");
                await _responseHandler.SendAsync(context, response, true);
            }, "AuthenticateUser");
        }

        /// <summary>
        /// Endpoint para refrescar tokens
        /// POST /auth/refresh
        /// </summary>
        [RouteConfiguration("/auth/refresh", HttpMethodType.POST)]
        public async Task RefreshToken(HttpListenerContext context)
        {
            await _baseApiHandler.ExecuteWithErrorHandling(context, async () =>
            {
                var refreshRequest = await context.GetModelAsync<RefreshTokenRequest>();

                if (refreshRequest == null || string.IsNullOrEmpty(refreshRequest.RefreshToken))
                {
                    await _baseApiHandler.SendErrorAsync(context, "Refresh token is required", HttpStatusCode.BadRequest);
                    return;
                }

                var result = await _credentialService.RefreshTokenAsync(refreshRequest.RefreshToken);
                if (result == null)
                {
                    _logger.LogWarning("[AUTH] Invalid or expired refresh token used");
                    await _baseApiHandler.SendErrorAsync(context, "Invalid or expired refresh token", HttpStatusCode.Unauthorized);
                    return;
                }

                var response = new RefreshTokenResponse
                {
                    AccessToken = result.Value.jwtToken,
                    RefreshToken = result.Value.refreshToken,
                    TokenType = "Bearer",
                    ExpiresIn = 3600
                };

                _logger.LogInformation("[AUTH] Tokens refreshed successfully");
                await _responseHandler.SendAsync(context, response, true);
            }, "RefreshToken");
        }

        /// <summary>
        /// Endpoint para logout y revocación de tokens
        /// POST /auth/logout
        /// </summary>
        [RouteConfiguration("/auth/logout", HttpMethodType.POST)]
        [Authorize]
        public async Task Logout(HttpListenerContext context)
        {
            await _baseApiHandler.ExecuteWithErrorHandling(context, async () =>
            {
                var logoutRequest = await context.GetModelAsync<LogoutRequest>();

                if (logoutRequest?.RefreshToken != null)
                {
                    await _credentialService.RevokeRefreshTokenAsync(logoutRequest.RefreshToken);
                }

                var userId = context.User?.Identity?.Name ?? "Unknown";
                _logger.LogInformation($"[AUTH] User '{userId}' logged out successfully");

                await _responseHandler.SendAsync(context, new { message = "Logged out successfully" }, true);
            }, "Logout");
        }

        #endregion

        #region API Key Management

        /// <summary>
        /// Endpoint para generar un nuevo API Key
        /// POST /auth/api-keys
        /// </summary>
        [RouteConfiguration("/auth/api-keys", HttpMethodType.POST)]
        [Authorize]
        public async Task GenerateApiKey(HttpListenerContext context)
        {
            await _baseApiHandler.ExecuteWithErrorHandling(context, async () =>
            {
                var request = await context.GetModelAsync<CreateApiKeyRequest>();

                if (request == null || string.IsNullOrEmpty(request.Name))
                {
                    await _baseApiHandler.SendErrorAsync(context, "API Key name is required", HttpStatusCode.BadRequest);
                    return;
                }

                var userId = context.User?.Identity?.Name;
                if (string.IsNullOrEmpty(userId))
                {
                    await _baseApiHandler.SendErrorAsync(context, "User not authenticated", HttpStatusCode.Unauthorized);
                    return;
                }

                var roles = request.Roles ?? new[] { "User" };
                var apiKey = await GenerateApiKeyWithLimitHandlingAsync(context, userId, request.Name, roles, request.ExpirationDays);
                if (apiKey == null)
                {
                    return;
                }

                var response = new CreateApiKeyResponse
                {
                    ApiKey = apiKey,
                    Name = request.Name,
                    Roles = roles,
                    ExpirationDays = request.ExpirationDays,
                    CreatedAt = DateTime.UtcNow
                };

                _logger.LogInformation($"[AUTH] API Key '{request.Name}' generated for user '{userId}'");
                await _responseHandler.SendAsync(context, response, true);
            }, "GenerateApiKey");
        }

        /// <summary>
        /// Endpoint para listar API Keys del usuario
        /// GET /auth/api-keys
        /// </summary>
        [RouteConfiguration("/auth/api-keys", HttpMethodType.GET)]
        [Authorize]
        public async Task GetUserApiKeys(HttpListenerContext context)
        {
            await _baseApiHandler.ExecuteWithErrorHandling(context, async () =>
            {
                var userId = context.User?.Identity?.Name;
                if (string.IsNullOrEmpty(userId))
                {
                    await _baseApiHandler.SendErrorAsync(context, "User not authenticated", HttpStatusCode.Unauthorized);
                    return;
                }

                var apiKeys = await _credentialService.GetUserApiKeysAsync(userId);

                var response = new GetApiKeysResponse
                {
                    ApiKeys = apiKeys.Select(ak => new ApiKeyResponseItem
                    {
                        Id = ak.Id,
                        Name = ak.Name,
                        PartialKey = ak.PartialKey,
                        Roles = ak.Roles,
                        CreatedAt = ak.CreatedAt,
                        ExpiresAt = ak.ExpiresAt,
                        LastUsedAt = ak.LastUsedAt,
                        IsActive = ak.IsActive
                    }).ToList()
                };

                await _responseHandler.SendAsync(context, response, true);
            }, "GetUserApiKeys");
        }

        /// <summary>
        /// Endpoint para revocar un API Key
        /// DELETE /auth/api-keys/{keyId}
        /// </summary>
        [RouteConfiguration("/auth/api-keys/revoke", HttpMethodType.POST)]
        [Authorize]
        public async Task RevokeApiKey(HttpListenerContext context)
        {
            await _baseApiHandler.ExecuteWithErrorHandling(context, async () =>
            {
                var request = await context.GetModelAsync<RevokeApiKeyRequest>();

                if (request == null || string.IsNullOrEmpty(request.ApiKey))
                {
                    await _baseApiHandler.SendErrorAsync(context, "API Key is required", HttpStatusCode.BadRequest);
                    return;
                }

                var success = await _credentialService.RevokeApiKeyAsync(request.ApiKey);
                if (!success)
                {
                    await _baseApiHandler.SendErrorAsync(context, "API Key not found or already revoked", HttpStatusCode.NotFound);
                    return;
                }

                _logger.LogInformation($"[AUTH] API Key revoked successfully");
                await _responseHandler.SendAsync(context, new { message = "API Key revoked successfully" }, true);
            }, "RevokeApiKey");
        }

        #endregion

        #region Token Validation Endpoints

        /// <summary>
        /// Endpoint para validar un token JWT
        /// POST /auth/validate-token
        /// </summary>
        [RouteConfiguration("/auth/validate-token", HttpMethodType.POST)]
        public async Task ValidateToken(HttpListenerContext context)
        {
            await _baseApiHandler.ExecuteWithErrorHandling(context, async () =>
            {
                var request = await context.GetModelAsync<ValidateTokenRequest>();

                if (request == null || string.IsNullOrEmpty(request.Token))
                {
                    await _baseApiHandler.SendErrorAsync(context, "Token is required", HttpStatusCode.BadRequest);
                    return;
                }

                var principal = _credentialService.ValidateJwtToken(request.Token);
                var isValid = principal != null;

                var response = new ValidateTokenResponse
                {
                    IsValid = isValid,
                    ExpiresAt = isValid ? DateTime.Parse(principal!.FindFirst("exp")?.Value ?? "0") : null,
                    UserId = isValid ? principal!.FindFirst("sub")?.Value : null,
                    Roles = isValid ? principal!.FindAll("role").Select(c => c.Value).ToArray() : Array.Empty<string>()
                };

                await _responseHandler.SendAsync(context, response, true);
            }, "ValidateToken");
        }

        #endregion

        #region Helper Methods

        private async Task<UserAuthInfo?> ValidateUserCredentials(string username, string password)
        {
            if (_demoConfig.Users.TryGetValue(username, out var userConfig))
            {
                if (userConfig.Password == password)
                {
                    return new UserAuthInfo
                    {
                        UserId = username,
                        Username = username,
                        Email = $"{username}@fastapi.com",
                        Roles = userConfig.Roles,
                        AdditionalClaims = new Dictionary<string, string>
                        {
                            ["preferred_username"] = username,
                            ["email"] = $"{username}@fastapi.com"
                        }
                    };
                }
            }

            return null;
        }

        private async Task<string?> GenerateApiKeyWithLimitHandlingAsync(HttpListenerContext context, string userId, string name, string[] roles, int? expirationDays)
        {
            try
            {
                return await _credentialService.GenerateApiKeyAsync(userId, name, roles, expirationDays);
            }
            catch (Exception ex) when (ex.Message.Contains("limit"))
            {
                _logger.LogWarning($"[AUTH] API Key limit reached for user '{userId}': {ex.Message}");
                await _baseApiHandler.SendErrorAsync(context, ex.Message, HttpStatusCode.BadRequest);
                return null;
            }
        }

        #endregion

        #region Data Transfer Objects

        public class LoginRequest
        {
            public string Username { get; set; } = string.Empty;
            public string Password { get; set; } = string.Empty;
        }

        public class AuthenticationResponse
        {
            public string AccessToken { get; set; } = string.Empty;
            public string RefreshToken { get; set; } = string.Empty;
            public string TokenType { get; set; } = string.Empty;
            public int ExpiresIn { get; set; }
            public UserInfo User { get; set; } = new();
        }

        public class UserInfo
        {
            public string UserId { get; set; } = string.Empty;
            public string Username { get; set; } = string.Empty;
            public string[] Roles { get; set; } = Array.Empty<string>();
            public string Email { get; set; } = string.Empty;
        }

        public class RefreshTokenRequest
        {
            public string RefreshToken { get; set; } = string.Empty;
        }

        public class RefreshTokenResponse
        {
            public string AccessToken { get; set; } = string.Empty;
            public string RefreshToken { get; set; } = string.Empty;
            public string TokenType { get; set; } = string.Empty;
            public int ExpiresIn { get; set; }
        }

        public class LogoutRequest
        {
            public string? RefreshToken { get; set; }
        }

        public class CreateApiKeyRequest
        {
            public string Name { get; set; } = string.Empty;
            public string[]? Roles { get; set; }
            public int? ExpirationDays { get; set; }
        }

        public class CreateApiKeyResponse
        {
            public string ApiKey { get; set; } = string.Empty;
            public string Name { get; set; } = string.Empty;
            public string[] Roles { get; set; } = Array.Empty<string>();
            public int? ExpirationDays { get; set; }
            public DateTime CreatedAt { get; set; }
        }

        public class GetApiKeysResponse
        {
            public List<ApiKeyResponseItem> ApiKeys { get; set; } = new();
        }

        public class ApiKeyResponseItem
        {
            public string Id { get; set; } = string.Empty;
            public string Name { get; set; } = string.Empty;
            public string PartialKey { get; set; } = string.Empty;
            public string[] Roles { get; set; } = Array.Empty<string>();
            public DateTime CreatedAt { get; set; }
            public DateTime? ExpiresAt { get; set; }
            public DateTime? LastUsedAt { get; set; }
            public bool IsActive { get; set; }
        }

        public class RevokeApiKeyRequest
        {
            public string ApiKey { get; set; } = string.Empty;
        }

        public class ValidateTokenRequest
        {
            public string Token { get; set; } = string.Empty;
        }

        public class ValidateTokenResponse
        {
            public bool IsValid { get; set; }
            public DateTime? ExpiresAt { get; set; }
            public string? UserId { get; set; }
            public string[] Roles { get; set; } = Array.Empty<string>();
        }

        private class UserAuthInfo
        {
            public string UserId { get; set; } = string.Empty;
            public string Username { get; set; } = string.Empty;
            public string Email { get; set; } = string.Empty;
            public string[] Roles { get; set; } = Array.Empty<string>();
            public Dictionary<string, string> AdditionalClaims { get; set; } = new();
        }

        #endregion
    }
}