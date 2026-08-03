using System.Net.WebSockets;
using System.Text;
using Spectre.Console;

namespace FastApi_NetCore.Tests.StreamingTestClient
{
    internal static class WebSocketTestRunner
    {
        public static async Task<ConnectionReport> RunAsync(
            StreamingTestConfig config,
            int connectionIndex,
            CancellationToken cancellationToken)
        {
            var report = new ConnectionReport
            {
                ConnectionId = $"WS-{connectionIndex:D3}",
                Protocol = StreamingProtocol.WebSocket,
                ConnectedAt = DateTime.UtcNow
            };

            var wsUri = new Uri(config.BaseUrl.Replace("http://", "ws://").Replace("https://", "wss://") + config.WsPath);
            using var ws = new ClientWebSocket();

            try
            {
                if (!config.QuietMode)
                    AnsiConsole.MarkupLine(report.ConnectionId + " [cyan]Connecting to[/] [yellow]" + wsUri + "[/]");

                await ws.ConnectAsync(wsUri, cancellationToken);
                report.ConnectedAt = DateTime.UtcNow;

                if (!config.QuietMode)
                    AnsiConsole.MarkupLine(report.ConnectionId + " [green]Connected at[/] " + report.ConnectedAt.ToString("HH:mm:ss.fff"));

                var buffer = new byte[4096];
                var lastActivity = DateTime.UtcNow;
                var testEndTime = DateTime.UtcNow.AddSeconds(config.TestDurationSeconds);

                using var heartbeatCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                var heartbeatTask = Task.CompletedTask;

                if (config.SendHeartbeats)
                {
                    heartbeatTask = Task.Run(async () =>
                    {
                        while (!heartbeatCts.IsCancellationRequested && ws.State == WebSocketState.Open)
                        {
                            try
                            {
                                await Task.Delay(config.HeartbeatIntervalMs, heartbeatCts.Token);
                                if (ws.State == WebSocketState.Open)
                                {
                                    var hb = Encoding.UTF8.GetBytes("__hb__");
                                    await ws.SendAsync(new ArraySegment<byte>(hb), WebSocketMessageType.Text, true, heartbeatCts.Token);
                                    report.HeartbeatsSent++;
                                    lastActivity = DateTime.UtcNow;
                                    if (!config.QuietMode)
                                        AnsiConsole.MarkupLine(report.ConnectionId + " [blue]Heartbeat sent at[/] " + DateTime.UtcNow.ToString("HH:mm:ss"));
                                }
                            }
                            catch (OperationCanceledException) { break; }
                            catch (Exception ex)
                            {
                                if (!config.QuietMode)
                                    AnsiConsole.MarkupLine(report.ConnectionId + " [red]Heartbeat error:[/] " + ex.Message);
                                break;
                            }
                        }
                    }, heartbeatCts.Token);
                }

                while (ws.State == WebSocketState.Open && DateTime.UtcNow < testEndTime && !cancellationToken.IsCancellationRequested)
                {
                    try
                    {
                        var receiveTask = ws.ReceiveAsync(new ArraySegment<byte>(buffer), cancellationToken);
                        var timeoutTask = Task.Delay(TimeSpan.FromSeconds(5), cancellationToken);
                        var completed = await Task.WhenAny(receiveTask, timeoutTask);

                        if (completed == timeoutTask)
                        {
                            if (!config.QuietMode)
                                AnsiConsole.MarkupLine(report.ConnectionId + " [yellow]Receive timeout (5s), connection still open[/]");
                            continue;
                        }

                        var result = await receiveTask;
                        lastActivity = DateTime.UtcNow;

                        if (result.MessageType == WebSocketMessageType.Close)
                        {
                            report.CloseCode = result.CloseStatus.HasValue ? (int)result.CloseStatus.Value : null;
                            report.DisconnectReason = result.CloseStatusDescription ?? "Server closed connection";
                            report.DisconnectedAt = DateTime.UtcNow;

                            if (!config.QuietMode)
                                AnsiConsole.MarkupLine(report.ConnectionId + " [red]Server closed:[/] " + report.DisconnectReason + " (code " + report.CloseCode + ")");

                            await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "Test done", CancellationToken.None);
                            break;
                        }

                        report.MessagesReceived++;
                        var msg = Encoding.UTF8.GetString(buffer, 0, result.Count);

                        if (!config.QuietMode && report.MessagesReceived <= 5)
                            AnsiConsole.MarkupLine(report.ConnectionId + " [green]Received:[/] " + msg.Substring(0, Math.Min(80, msg.Length)));
                    }
                    catch (WebSocketException wsex)
                    {
                        report.DisconnectedAt = DateTime.UtcNow;
                        report.DisconnectReason = $"WebSocketException: {wsex.Message}";
                        report.CloseCode = (int?)wsex.WebSocketErrorCode;
                        if (!config.QuietMode)
                            AnsiConsole.MarkupLine(report.ConnectionId + " [red]WebSocket error:[/] " + wsex.Message);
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

                heartbeatCts.Cancel();
                try { await heartbeatTask; } catch { }

                if (ws.State == WebSocketState.Open)
                {
                    try
                    {
                        await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "Test complete", CancellationToken.None);
                    }
                    catch { }
                    if (!report.DisconnectedAt.HasValue)
                        report.DisconnectedAt = DateTime.UtcNow;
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
