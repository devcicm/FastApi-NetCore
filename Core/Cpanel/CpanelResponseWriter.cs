using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace FastApi_NetCore.Core.Cpanel
{
    /// <summary>
    /// Centralized JSON response writer for the Cpanel sub-application.
    /// Eliminates the WriteJsonResponse duplication across 11 Cpanel handlers.
    /// </summary>
    public static class CpanelResponseWriter
    {
        private static readonly JsonSerializerOptions CamelCaseOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        public static async Task WriteJsonResponse(HttpListenerResponse response, int statusCode, object? data)
        {
            response.StatusCode = statusCode;
            response.ContentType = "application/json; charset=utf-8";
            response.Headers["Cache-Control"] = "no-cache";

            if (data != null)
            {
                var json = JsonSerializer.Serialize(data, CamelCaseOptions);
                var bytes = Encoding.UTF8.GetBytes(json);
                response.ContentLength64 = bytes.Length;
                await response.OutputStream.WriteAsync(bytes);
            }
            else
            {
                response.ContentLength64 = 0;
            }
        }
    }
}
