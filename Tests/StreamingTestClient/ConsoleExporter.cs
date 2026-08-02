using Spectre.Console;

namespace FastApi_NetCore.Tests.StreamingTestClient
{
    public static class ConsoleExporter
    {
        public static void Export(StreamingTestResults results, StreamingTestConfig config)
        {
            if (config.QuietMode)
            {
                ExportQuiet(results);
                return;
            }

            AnsiConsole.WriteLine();

            var panel = new Panel(
                new Markup($"[bold]Test Started:[/] {results.TestStartedAt:yyyy-MM-dd HH:mm:ss}\n" +
                          $"[bold]Test Ended:[/]   {results.TestEndedAt:yyyy-MM-dd HH:mm:ss}\n" +
                          $"[bold]Duration:[/]     {results.TotalDuration:hh\\:mm\\:ss}"))
                .Header(" Test Window ")
                .BorderColor(Color.Grey);
            AnsiConsole.Write(panel);
            AnsiConsole.WriteLine();

            var summaryTable = new Table()
                .Border(TableBorder.Rounded)
                .BorderColor(Color.Cyan1)
                .Title("[bold cyan]Streaming Connection Summary[/]")
                .AddColumn(new TableColumn("[u]Metric[/]").RightAligned())
                .AddColumn(new TableColumn("[u]Value[/]"));

            summaryTable.AddRow("Connections Attempted", $"[yellow]{results.TotalConnectionsAttempted}[/]");
            summaryTable.AddRow("Connections Established", $"[green]{results.TotalConnectionsEstablished}[/]");
            summaryTable.AddRow("Connections Survived", $"[green]{results.TotalConnectionsSurvived}[/]");
            summaryTable.AddRow("Survival Rate", SurvivalRateColor(results.SurvivalRate));
            summaryTable.AddRow("Total Messages Received", $"[blue]{results.TotalMessagesReceived}[/]");
            summaryTable.AddRow("Total Heartbeats Sent", $"[blue]{results.TotalHeartbeatsSent}[/]");
            summaryTable.AddRow("Avg Connection Duration", $"[yellow]{results.AverageConnectionDurationSeconds:F1}s[/]");

            AnsiConsole.Write(summaryTable);
            AnsiConsole.WriteLine();

            var connectionTable = new Table()
                .Border(TableBorder.Rounded)
                .BorderColor(Color.Grey)
                .Title("[bold]Per-Connection Report[/]")
                .AddColumn("ID")
                .AddColumn("Protocol")
                .AddColumn(new TableColumn("Duration").RightAligned())
                .AddColumn(new TableColumn("Msgs").RightAligned())
                .AddColumn(new TableColumn("HBs").RightAligned())
                .AddColumn("Status")
                .AddColumn("Disconnect Reason");

            foreach (var r in results.ConnectionReports.OrderBy(x => x.ConnectionId))
            {
                var survived = r.DisconnectReason?.Contains("survived") == true;
                var statusColor = survived ? "green" : "red";
                var statusText = survived ? "✓ ALIVE" : "✗ DEAD";

                connectionTable.AddRow(
                    $"[grey]{r.ConnectionId}[/]",
                    ProtocolColor(r.Protocol),
                    $"[yellow]{r.Duration.TotalSeconds:F1}s[/]",
                    $"[blue]{r.MessagesReceived}[/]",
                    $"[blue]{r.HeartbeatsSent}[/]",
                    $"[{statusColor}]{statusText}[/]",
                    $"[dim]{Markup.Escape(r.DisconnectReason ?? "N/A")}[/]"
                );
            }

            AnsiConsole.Write(connectionTable);
            AnsiConsole.WriteLine();

            if (results.DisconnectReasons.Any())
            {
                var reasonsTable = new Table()
                    .Border(TableBorder.Rounded)
                    .BorderColor(Color.Red)
                    .Title("[bold red]Disconnect Reasons[/]")
                    .AddColumn("Reason")
                    .AddColumn(new TableColumn("Count").RightAligned());

                foreach (var kvp in results.DisconnectReasons.OrderByDescending(x => x.Value))
                {
                    var color = kvp.Key.Contains("survived") ? "green" : "red";
                    reasonsTable.AddRow($"[{color}]{Markup.Escape(kvp.Key)}[/]", $"[{color}]{kvp.Value}[/]");
                }

                AnsiConsole.Write(reasonsTable);
                AnsiConsole.WriteLine();
            }

            AnsiConsole.Write(new Panel(
                new Markup($"[dim]{results.CloudflareNote}[/]"))
                .Header(" Cloudflare Keep-Alive Note ")
                .BorderColor(Color.Blue1));
        }

        private static void ExportQuiet(StreamingTestResults results)
        {
            Console.WriteLine();
            Console.WriteLine("═══════════════════════════════════════════════════════");
            Console.WriteLine("          STREAMING CONNECTION TEST RESULTS             ");
            Console.WriteLine("═══════════════════════════════════════════════════════");
            Console.WriteLine($"  Duration:                  {results.TotalDuration:hh\\:mm\\:ss}");
            Console.WriteLine($"  Connections Attempted:     {results.TotalConnectionsAttempted}");
            Console.WriteLine($"  Connections Established:   {results.TotalConnectionsEstablished}");
            Console.WriteLine($"  Connections Survived:      {results.TotalConnectionsSurvived}");
            Console.WriteLine($"  Survival Rate:             {results.SurvivalRate:F1}%");
            Console.WriteLine($"  Total Messages Received:   {results.TotalMessagesReceived}");
            Console.WriteLine($"  Total Heartbeats Sent:     {results.TotalHeartbeatsSent}");
            Console.WriteLine($"  Avg Connection Duration:   {results.AverageConnectionDurationSeconds:F1}s");
            Console.WriteLine("═══════════════════════════════════════════════════════");
            Console.WriteLine();
            Console.WriteLine("Per-Connection Details:");
            Console.WriteLine("───────────────────────────────────────────────────────");
            foreach (var r in results.ConnectionReports.OrderBy(x => x.ConnectionId))
            {
                var survived = r.DisconnectReason?.Contains("survived") == true;
                Console.WriteLine($"  {r.ConnectionId} [{r.Protocol,-9}] {r.Duration.TotalSeconds,7:F1}s  " +
                                  $"Msgs={r.MessagesReceived,-4} HBs={r.HeartbeatsSent,-4} " +
                                  $"{(survived ? "ALIVE " : "DEAD  ")} {r.DisconnectReason}");
            }
            Console.WriteLine("═══════════════════════════════════════════════════════");
        }

        private static string SurvivalRateColor(double rate) => rate switch
        {
            >= 95 => $"[bold green]{rate:F1}%[/]",
            >= 80 => $"[bold yellow]{rate:F1}%[/]",
            _ => $"[bold red]{rate:F1}%[/]"
        };

        private static string ProtocolColor(StreamingProtocol protocol) => protocol switch
        {
            StreamingProtocol.WebSocket => "[cyan]WebSocket[/]",
            StreamingProtocol.SSE => "[magenta]SSE[/]",
            _ => "[grey]Unknown[/]"
        };
    }
}
