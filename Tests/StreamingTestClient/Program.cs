using System.Diagnostics;
using Spectre.Console;
using FastApi_NetCore.Tests.StreamingTestClient;

var config = new StreamingTestConfig();

for (int i = 0; i < args.Length; i++)
{
    switch (args[i].ToLower())
    {
        case "-u":
        case "--url":
            if (i + 1 < args.Length) config.BaseUrl = args[++i];
            break;
        case "--ws-path":
            if (i + 1 < args.Length) config.WsPath = args[++i];
            break;
        case "--sse-path":
            if (i + 1 < args.Length) config.SsePath = args[++i];
            break;
        case "-c":
        case "--connections":
            if (i + 1 < args.Length) config.ConnectionCount = int.Parse(args[++i]);
            break;
        case "-d":
        case "--duration":
            if (i + 1 < args.Length) config.TestDurationSeconds = int.Parse(args[++i]);
            break;
        case "--heartbeat-ms":
            if (i + 1 < args.Length) config.HeartbeatIntervalMs = int.Parse(args[++i]);
            break;
        case "--no-heartbeat":
            config.SendHeartbeats = false;
            break;
        case "-q":
        case "--quiet":
            config.QuietMode = true;
            break;
        case "-o":
        case "--output":
            if (i + 1 < args.Length) config.JsonOutputPath = args[++i];
            break;
        case "--help":
            PrintHelp();
            return;
    }
}

if (config.QuietMode)
{
    Console.WriteLine("FastApi NetCore Streaming Test Client");
    Console.WriteLine("======================================");
    Console.WriteLine($"  Base URL:           {config.BaseUrl}");
    Console.WriteLine($"  WS Path:            {config.WsPath}");
    Console.WriteLine($"  SSE Path:           {config.SsePath}");
    Console.WriteLine($"  Connections:        {config.ConnectionCount} (split: WS={config.ConnectionCount / 2}, SSE={config.ConnectionCount - config.ConnectionCount / 2})");
    Console.WriteLine($"  Test Duration:      {config.TestDurationSeconds}s");
    Console.WriteLine($"  Heartbeat Interval: {(config.SendHeartbeats ? config.HeartbeatIntervalMs + "ms" : "DISABLED")}");
    Console.WriteLine($"  Cloudflare Note:    Heartbeats must be < 100s (Proxy Read Timeout)");
    Console.WriteLine();
}
else
{
    AnsiConsole.Write(new FigletText("Streaming Test").Centered().Color(Color.Cyan1));
    AnsiConsole.MarkupLine("[bold cyan]FastApi NetCore Streaming Connection Test[/]");
    AnsiConsole.MarkupLine("[dim]Validates WebSocket and SSE connections stay open over time[/]");
    AnsiConsole.WriteLine();

    var grid = new Grid()
        .AddColumn(new GridColumn().NoWrap().PadRight(2))
        .AddColumn()
        .AddRow("[yellow]Base URL[/]", config.BaseUrl)
        .AddRow("[yellow]WS Path[/]", config.WsPath)
        .AddRow("[yellow]SSE Path[/]", config.SsePath)
        .AddRow("[yellow]Connections[/]", $"{config.ConnectionCount} (split WS/SSE)")
        .AddRow("[yellow]Duration[/]", $"{config.TestDurationSeconds}s")
        .AddRow("[yellow]Heartbeats[/]", config.SendHeartbeats ? $"every {config.HeartbeatIntervalMs}ms" : "[red]DISABLED[/]")
        .AddRow("[yellow]Cloudflare Profile[/]", "Heartbeats < 100s Proxy Read Timeout");
    AnsiConsole.Write(new Panel(grid).Header("Configuration").BorderColor(Color.Yellow));
    AnsiConsole.WriteLine();
}

var results = new StreamingTestResults
{
    TestStartedAt = DateTime.UtcNow
};

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (s, e) =>
{
    e.Cancel = true;
    cts.Cancel();
    if (!config.QuietMode)
        AnsiConsole.MarkupLine("[yellow]Cancellation requested...[/]");
};

var sw = Stopwatch.StartNew();
var connectionTasks = new List<Task<ConnectionReport>>();
var halfCount = config.ConnectionCount / 2;
var sseCount = config.ConnectionCount - halfCount;

for (int i = 0; i < halfCount; i++)
    connectionTasks.Add(WebSocketTestRunner.RunAsync(config, i, cts.Token));

for (int i = 0; i < sseCount; i++)
    connectionTasks.Add(SseTestRunner.RunAsync(config, i, cts.Token));

results.TotalConnectionsAttempted = connectionTasks.Count;
var completedReports = await Task.WhenAll(connectionTasks);
results.ConnectionReports = completedReports.ToList();
sw.Stop();

results.TestEndedAt = DateTime.UtcNow;
results.TotalDuration = sw.Elapsed;

foreach (var r in results.ConnectionReports)
{
    if (r.ConnectedAt > DateTime.MinValue && r.DisconnectedAt.HasValue)
    {
        results.TotalConnectionsEstablished++;
        if (r.DisconnectReason?.Contains("survived") == true || r.Duration.TotalSeconds >= config.TestDurationSeconds - 5)
            results.TotalConnectionsSurvived++;
        results.TotalMessagesReceived += r.MessagesReceived;
        results.TotalHeartbeatsSent += r.HeartbeatsSent;

        var reason = r.DisconnectReason ?? "Unknown";
        if (!results.DisconnectReasons.ContainsKey(reason))
            results.DisconnectReasons[reason] = 0;
        results.DisconnectReasons[reason]++;
    }
}

ConsoleExporter.Export(results, config);

if (!string.IsNullOrEmpty(config.JsonOutputPath))
    await JsonExporter.ExportAsync(results, config.JsonOutputPath);

Environment.Exit(results.SurvivalRate >= 95.0 ? 0 : 1);

static void PrintHelp()
{
    Console.WriteLine("FastApi NetCore Streaming Test Client");
    Console.WriteLine();
    Console.WriteLine("Usage: StreamingTestClient [options]");
    Console.WriteLine();
    Console.WriteLine("Options:");
    Console.WriteLine("  -u, --url <url>           Base URL (default: http://localhost:15099)");
    Console.WriteLine("  --ws-path <path>          WebSocket path (default: /ws/echo)");
    Console.WriteLine("  --sse-path <path>         SSE path (default: /sse/events)");
    Console.WriteLine("  -c, --connections <n>     Number of concurrent connections (default: 5)");
    Console.WriteLine("  -d, --duration <sec>      Test duration in seconds (default: 240)");
    Console.WriteLine("  --heartbeat-ms <ms>       Heartbeat interval (default: 30000)");
    Console.WriteLine("  --no-heartbeat            Disable heartbeats (tests raw idle behavior)");
    Console.WriteLine("  -q, --quiet               Quiet mode (no fancy output)");
    Console.WriteLine("  -o, --output <path>       JSON output path");
    Console.WriteLine("  --help                    Show this help");
    Console.WriteLine();
    Console.WriteLine("Examples:");
    Console.WriteLine("  # Test with default Cloudflare-compatible heartbeat (30s, 4min duration):");
    Console.WriteLine("  StreamingTestClient --duration 240 --heartbeat-ms 30000");
    Console.WriteLine();
    Console.WriteLine("  # Test WITHOUT heartbeats (will likely fail at 100s idle cutoff):");
    Console.WriteLine("  StreamingTestClient --duration 180 --no-heartbeat");
    Console.WriteLine();
    Console.WriteLine("  # Stress test: 20 connections, 5 minutes:");
    Console.WriteLine("  StreamingTestClient -c 20 -d 300 --heartbeat-ms 45000");
    Console.WriteLine();
    Console.WriteLine("Cloudflare Notes:");
    Console.WriteLine("  Heartbeats MUST be < 100s (Proxy Read Timeout default).");
    Console.WriteLine("  Recommended interval: 30-45s.");
    Console.WriteLine("  See Guia_KeepAlive_Cloudflare_WS_SSE_gRPC_TCP.docx for details.");
}
