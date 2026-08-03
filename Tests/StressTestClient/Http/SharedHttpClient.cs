using System.Net.Http;
using System.Text;
using System.Text.Json;
using FastApi_NetCore.Tests.StressTestClient.Models;

namespace FastApi_NetCore.Tests.StressTestClient.Http;

public sealed class SharedHttpClient : IDisposable
{
    private readonly HttpClient _httpClient;
    private readonly HttpClientHandler _handler;
    private readonly string _token;
    private bool _disposed;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public SharedHttpClient(string baseUrl, string token, bool insecure = false)
    {
        _handler = new HttpClientHandler();

        if (insecure)
        {
            _handler.ServerCertificateCustomValidationCallback = (_, _, _, _) => true;
        }

        _httpClient = new HttpClient(_handler)
        {
            BaseAddress = new Uri(baseUrl),
            Timeout = TimeSpan.FromSeconds(30)
        };

        _httpClient.DefaultRequestHeaders.Add("Accept", "application/json");
        _httpClient.DefaultRequestHeaders.Add("User-Agent", "StressTestClient/1.0");
        if (!string.IsNullOrEmpty(token) && token != "dummy")
        {
            _httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");
        }
        _httpClient.DefaultRequestHeaders.Add("Accept", "application/json");

        _token = token;
    }

    public async Task<IngestResponse> SendIngestAsync(
        string url,
        string batchId,
        string source,
        int batchSize,
        CancellationToken cancellationToken = default)
    {
        HttpResponseMessage response;
        string responseBody;

        if (url.Contains("/hello"))
        {
            var getRequest = new HttpRequestMessage(HttpMethod.Get, url);
            response = await _httpClient.SendAsync(getRequest, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            responseBody = await response.Content.ReadAsStringAsync(cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                return new IngestResponse { Success = true, BatchId = batchId, PointsReceived = batchSize, ProcessingTimeMs = 0 };
            }
            throw new HttpRequestException($"HTTP {(int)response.StatusCode}: {responseBody}");
        }
        else
        {
            var request = new HttpRequestMessage(HttpMethod.Post, url);

            var body = new IngestRequest
            {
                BatchId = batchId,
                Source = source,
                DataPoints = GenerateDataPoints(batchSize)
            };

            var json = JsonSerializer.Serialize(body, JsonOptions);
            request.Content = new StringContent(json, Encoding.UTF8, "application/json");

            response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            responseBody = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                throw new HttpRequestException($"HTTP {(int)response.StatusCode}: {responseBody}");
            }

            return JsonSerializer.Deserialize<IngestResponse>(responseBody, JsonOptions)
                   ?? throw new InvalidOperationException("Failed to deserialize response");
        }
    }

    private static List<DataPoint> GenerateDataPoints(int count)
    {
        var points = new List<DataPoint>(count);
        var now = DateTime.UtcNow;

        for (int i = 0; i < count; i++)
        {
            points.Add(new DataPoint
            {
                Metric = $"test.metric.{Guid.NewGuid():N}",
                Value = Random.Shared.NextDouble() * 100,
                Timestamp = now
            });
        }

        return points;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _httpClient.Dispose();
        _handler.Dispose();
    }
}

public sealed class IngestRequest
{
    [System.Text.Json.Serialization.JsonPropertyName("batchId")]
    public string BatchId { get; set; } = string.Empty;

    [System.Text.Json.Serialization.JsonPropertyName("source")]
    public string Source { get; set; } = string.Empty;

    [System.Text.Json.Serialization.JsonPropertyName("dataPoints")]
    public List<DataPoint> DataPoints { get; set; } = new();
}

public sealed class DataPoint
{
    [System.Text.Json.Serialization.JsonPropertyName("metric")]
    public string Metric { get; set; } = string.Empty;

    [System.Text.Json.Serialization.JsonPropertyName("value")]
    public double Value { get; set; }

    [System.Text.Json.Serialization.JsonPropertyName("timestamp")]
    public DateTime Timestamp { get; set; }
}

public sealed class IngestResponse
{
    [System.Text.Json.Serialization.JsonPropertyName("success")]
    public bool Success { get; set; }

    [System.Text.Json.Serialization.JsonPropertyName("batchId")]
    public string BatchId { get; set; } = string.Empty;

    [System.Text.Json.Serialization.JsonPropertyName("pointsReceived")]
    public int PointsReceived { get; set; }

    [System.Text.Json.Serialization.JsonPropertyName("processingTimeMs")]
    public double ProcessingTimeMs { get; set; }

    [System.Text.Json.Serialization.JsonPropertyName("tenantId")]
    public string TenantId { get; set; } = string.Empty;

    [System.Text.Json.Serialization.JsonPropertyName("error")]
    public string? Error { get; set; }
}
