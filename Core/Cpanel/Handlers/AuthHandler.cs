using FastApi_NetCore.Core.Cpanel.Configuration;
using FastApi_NetCore.Core.Interfaces;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IdentityModel.Tokens.Jwt;
using System.IO;
using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace FastApi_NetCore.Core.Cpanel.Handlers
{
    public class AuthHandler
    {
        private readonly ILoggerService _logger;
        private readonly CpanelConfig _config;
        private readonly ConcurrentDictionary<string, UserSession> _sessions;
        private readonly JwtTokenGenerator _tokenGenerator;

        public AuthHandler(ILoggerService logger, CpanelConfig config)
        {
            _logger = logger;
            _config = config;
            _sessions = new ConcurrentDictionary<string, UserSession>();
            _tokenGenerator = new JwtTokenGenerator(config.Jwt);
        }

        public async Task HandleLoginAsync(HttpListenerContext context)
        {
            if (context.Request.HttpMethod != "POST")
            {
                await WriteJsonResponse(context.Response, 405, new { error = "Method Not Allowed" });
                return;
            }

            try
            {
                using var reader = new StreamReader(context.Request.InputStream);
                var body = await reader.ReadToEndAsync();
                var request = JsonSerializer.Deserialize<LoginRequest>(body, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

                if (request == null || string.IsNullOrEmpty(request.Email) || string.IsNullOrEmpty(request.Password))
                {
                    await WriteJsonResponse(context.Response, 400, new { error = "Email and password are required" });
                    return;
                }

                var user = ValidateCredentials(request.Email, request.Password);
                if (user == null)
                {
                    _logger.LogWarning($"[CPANEL-AUTH] Failed login attempt for {request.Email}");
                    await WriteJsonResponse(context.Response, 401, new { success = false, error = "Invalid credentials" });
                    return;
                }

                var token = _tokenGenerator.GenerateToken(user);
                var refreshToken = _tokenGenerator.GenerateRefreshToken();

                _sessions[user.UserId] = new UserSession
                {
                    UserId = user.UserId,
                    Email = user.Email,
                    Role = user.Role,
                    Token = token,
                    RefreshToken = refreshToken,
                    CreatedAt = DateTime.UtcNow,
                    ExpiresAt = DateTime.UtcNow.AddMinutes(_config.Jwt.ExpirationMinutes)
                };

                _logger.LogInformation($"[CPANEL-AUTH] User logged in: {request.Email}");

                await WriteJsonResponse(context.Response, 200, new
                {
                    success = true,
                    token,
                    refreshToken,
                    user = new
                    {
                        userId = user.UserId,
                        email = user.Email,
                        role = user.Role
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError($"[CPANEL-AUTH] Login error: {ex.Message}");
                await WriteJsonResponse(context.Response, 500, new { error = "Internal server error" });
            }
        }

        public async Task HandleRefreshAsync(HttpListenerContext context)
        {
            if (context.Request.HttpMethod != "POST")
            {
                await WriteJsonResponse(context.Response, 405, new { error = "Method Not Allowed" });
                return;
            }

            try
            {
                using var reader = new StreamReader(context.Request.InputStream);
                var body = await reader.ReadToEndAsync();
                var request = JsonSerializer.Deserialize<RefreshRequest>(body, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

                if (request == null || string.IsNullOrEmpty(request.RefreshToken))
                {
                    await WriteJsonResponse(context.Response, 400, new { error = "Refresh token is required" });
                    return;
                }

                foreach (var session in _sessions.Values)
                {
                    if (session.RefreshToken == request.RefreshToken && session.ExpiresAt > DateTime.UtcNow)
                    {
                        var user = new CpanelUser
                        {
                            UserId = session.UserId,
                            Email = session.Email,
                            Role = session.Role
                        };

                        var newToken = _tokenGenerator.GenerateToken(user);
                        var newRefreshToken = _tokenGenerator.GenerateRefreshToken();

                        session.Token = newToken;
                        session.RefreshToken = newRefreshToken;
                        session.ExpiresAt = DateTime.UtcNow.AddMinutes(_config.Jwt.ExpirationMinutes);

                        await WriteJsonResponse(context.Response, 200, new
                        {
                            success = true,
                            token = newToken,
                            refreshToken = newRefreshToken
                        });
                        return;
                    }
                }

                await WriteJsonResponse(context.Response, 401, new { error = "Invalid or expired refresh token" });
            }
            catch (Exception ex)
            {
                _logger.LogError($"[CPANEL-AUTH] Refresh error: {ex.Message}");
                await WriteJsonResponse(context.Response, 500, new { error = "Internal server error" });
            }
        }

        private CpanelUser? ValidateCredentials(string email, string password)
        {
            if (email == "admin@cpanel.local" && password == "admin123")
            {
                return new CpanelUser
                {
                    UserId = "user_admin_001",
                    Email = email,
                    Role = "AdminMaestro",
                    Permissions = new[] { "*" }
                };
            }

            if (email == "operator@cpanel.local" && password == "operator123")
            {
                return new CpanelUser
                {
                    UserId = "user_operator_001",
                    Email = email,
                    Role = "Operator",
                    Permissions = new[] { "tenants:read", "contracts:read", "settings:read", "waf:read" }
                };
            }

            return null;
        }

        public static async Task WriteJsonResponse(HttpListenerResponse response, int statusCode, object? data)
        {
            response.StatusCode = statusCode;
            response.ContentType = "application/json; charset=utf-8";

            if (data != null)
            {
                var json = JsonSerializer.Serialize(data, new JsonSerializerOptions
                {
                    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                    DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
                });
                var bytes = Encoding.UTF8.GetBytes(json);
                response.ContentLength64 = bytes.Length;
                await response.OutputStream.WriteAsync(bytes);
            }
            else
            {
                response.ContentLength64 = 0;
            }
        }

        private class LoginRequest
        {
            public string? Email { get; set; }
            public string? Password { get; set; }
        }

        private class RefreshRequest
        {
            public string? RefreshToken { get; set; }
        }

        private class UserSession
        {
            public string UserId { get; set; } = string.Empty;
            public string Email { get; set; } = string.Empty;
            public string Role { get; set; } = string.Empty;
            public string Token { get; set; } = string.Empty;
            public string RefreshToken { get; set; } = string.Empty;
            public DateTime CreatedAt { get; set; }
            public DateTime ExpiresAt { get; set; }
        }
    }

    public class CpanelUser
    {
        public string UserId { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty;
        public string[] Permissions { get; set; } = Array.Empty<string>();
    }

    public class JwtTokenGenerator
    {
        private readonly JwtConfig _config;

        public JwtTokenGenerator(JwtConfig config)
        {
            _config = config;
        }

        public string GenerateToken(CpanelUser user)
        {
            var securityKey = new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(_config.SecretKey));
            var credentials = new Microsoft.IdentityModel.Tokens.SigningCredentials(
                securityKey, Microsoft.IdentityModel.Tokens.SecurityAlgorithms.HmacSha256);

            var claims = new[]
            {
                new Claim(JwtRegisteredClaimNames.Sub, user.UserId),
                new Claim(JwtRegisteredClaimNames.Email, user.Email),
                new Claim(ClaimTypes.Role, user.Role),
                new Claim("permissions", string.Join(",", user.Permissions)),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
            };

            var token = new JwtSecurityToken(
                issuer: _config.Issuer,
                audience: _config.Audience,
                claims: claims,
                expires: DateTime.UtcNow.AddMinutes(_config.ExpirationMinutes),
                signingCredentials: credentials);

            return new JwtSecurityTokenHandler().WriteToken(token);
        }

        public string GenerateRefreshToken()
        {
            return Convert.ToBase64String(Guid.NewGuid().ToByteArray()) + 
                   Convert.ToBase64String(Guid.NewGuid().ToByteArray());
        }
    }
}
