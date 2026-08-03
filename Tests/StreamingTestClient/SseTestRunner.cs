using System.Net.Http.Headers;
using Spectre.Console;

namespace FastApi_NetCore.Tests.StreamingTestClient
{
    internal static class SseTestRunner
    {
        public static async Task<ConnectionReport> RunAsync(
            StreamingTestConfig config,
            int connectionIndex,
            CancellationToken cancellationToken)
        {
            var report = new ConnectionReport
            {
                ConnectionId = $"SSE-{connectionIndex:D3}",
                Protocol = StreamingProtocol.SSE,
                ConnectedAt = DateTime.UtcNow
            };

            var sseUri = new Uri(config.BaseUrl + config.SsePath);

            try
            {
                if (!config.QuietMode)
                    AnsiConsole.MarkupLine(report.ConnectionId + " [cyan]Connecting to[/] [yellow]" + sseUri + "[/]");

                using var httpClient = new HttpClient
                {
                    Timeout = Timeout.InfiniteTimeSpan
                };

                var request = new HttpRequestMessage(HttpMethod.Get, sseUri);
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));

                using var response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

                if (!response.IsSuccessStatusCode)
                {
                    report.DisconnectedAt = DateTime.UtcNow;
                    report.DisconnectReason = $"HTTP {(int)response.StatusCode} {response.StatusCode}";
                    if (!config.QuietMode)
                        AnsiConsole.MarkupLine(report.ConnectionId + " [red]HTTP error:[/] " + response.StatusCode);
                    return report;
                }

                report.ConnectedAt = DateTime.UtcNow;
                if (!config.QuietMode)
                    AnsiConsole.MarkupLine(report.ConnectionId + " [green]Connected at[/] " + report.ConnectedAt.ToString("HH:mm:ss.fff"));

                using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
                using var reader = new StreamReader(stream);

                var testEndTime = DateTime.UtcNow.AddSeconds(config.TestDurationSeconds);
                var buffer = new char[4096];

                while (!cancellationToken.IsCancellationRequested && DateTime.UtcNow < testEndTime)
                {
                    try
                    {
                        var readTask = reader.ReadAsync(buffer, 0, buffer.Length);
                        var timeoutTask = Task.Delay(TimeSpan.FromSeconds(10), cancellationToken);
                        var completed = await Task.WhenAny(readTask, timeoutTask);

                        if (completed == timeoutTask)
                        {
                            if (!config.QuietMode)
                                AnsiConsole.MarkupLine(report.ConnectionId + " [yellow]SSE read timeout (10s), checking connection...[/]");
                            continue;
                        }

                        var charsRead = await readTask;
                        if (charsRead == 0)
                        {
                            report.DisconnectedAt = DateTime.UtcNow;
                            report.DisconnectReason = "Stream ended (server closed)";
                            if (!config.QuietMode)
                                AnsiConsole.MarkupLine(report.ConnectionId + " [red]Stream ended[/]");
                            break;
                        }

                        report.MessagesReceived++;
                        if (!config.QuietMode && report.MessagesReceived <= 5)
                        {
                            var preview = new string(buffer, 0, Math.Min(charsRead, 100));
                            AnsiConsole.MarkupLine(report.ConnectionId + " [green]Received:[/] " + preview.Replace("\n", "\\n"));
                        }
                    }
                    catch (IOException ioex)
                    {
                        report.DisconnectedAt = DateTime.UtcNow;
                        report.DisconnectReason = $"IO error: {ioex.Message}";
                        if (!config.QuietMode)
                            AnsiConsole.MarkupLine(report.ConnectionId + " [red]IO error:[/] " + ioex.Message);
                        break;
                    }
                    catch (Exception ex)
                    {
                        report.DisconnectedAt = DateTime.UtcNow;
                        report.DisconnectReason = $"Exception: {ex.Message}";
                        if (!config.QuietMode)
                            AnsiConsole.MarkupLine(report.ConnectionId + " [red]Error:[/] " + ex.Message);
                        break;
                    }
                }

                if (!report.DisconnectedAt.HasValue)
                {
                    report.DisconnectedAt = testEndTime;
                    report.DisconnectReason = "Test duration completed (connection survived)";
                }
            }
            catch (Exception ex)
            {
                report.DisconnectedAt = DateTime.UtcNow;
                report.DisconnectReason = $"Connection failed: {ex.Message}";
                if (!config.QuietMode)
                    AnsiConsole.MarkupLine(report.ConnectionId + " [red]Failed to connect:[/] " + ex.Message);
            }

            return report;
        }
    }
}
