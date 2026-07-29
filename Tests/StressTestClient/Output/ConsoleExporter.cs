using FastApi_NetCore.Tests.StressTestClient.Models;

namespace FastApi_NetCore.Tests.StressTestClient.Output;

public static class ConsoleExporter
{
    public static void Export(StressTestResults results)
    {
        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine();
        Console.WriteLine("╔══════════════════════════════════════════════════════════════════╗");
        Console.WriteLine("║                    FINAL TEST RESULTS                           ║");
        Console.WriteLine("╠══════════════════════════════════════════════════════════════════╣");
        Console.ResetColor();

        Console.WriteLine($"║  Test ID:      {results.TestId}".PadRight(67) + "║");
        Console.WriteLine($"║  Duration:     {results.DurationSeconds:F2} seconds".PadRight(67) + "║");
        Console.WriteLine($"║  Target RPS:  {results.Configuration.TargetRps:N0}".PadRight(67) + "║");
        Console.WriteLine($"║  Actual RPS:  {results.Configuration.ActualRps:N2}".PadRight(67) + "║");

        Console.ForegroundColor = ConsoleColor.Green;
        Console.WriteLine("╠══════════════════════════════════════════════════════════════════╣");
        Console.WriteLine("║  REQUESTS".PadRight(67) + "║");
        Console.ResetColor();

        var errorColor = results.Results.ErrorRate > 0 ? ConsoleColor.Red : ConsoleColor.Green;
        Console.WriteLine($"║  Total:        {results.Results.TotalRequests:N0}".PadRight(67) + "║");
        Console.ForegroundColor = ConsoleColor.Green;
        Console.WriteLine($"║  Successful:   {results.Results.SuccessfulRequests:N0}".PadRight(67) + "║");
        Console.ResetColor();
        Console.ForegroundColor = errorColor;
        Console.WriteLine($"║  Failed:       {results.Results.FailedRequests:N0}".PadRight(67) + "║");
        Console.ResetColor();
        Console.WriteLine($"║  Error Rate:  {results.Results.ErrorRate:F2}%".PadRight(67) + "║");

        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.WriteLine("╠══════════════════════════════════════════════════════════════════╣");
        Console.WriteLine("║  LATENCY (ms)".PadRight(67) + "║");
        Console.ResetColor();

        Console.WriteLine($"║  Min:         {results.Results.Latency.Min:F2}".PadRight(67) + "║");
        Console.WriteLine($"║  Mean:        {results.Results.Latency.Mean:F2}".PadRight(67) + "║");
        Console.WriteLine($"║  P50:         {results.Results.Latency.P50:F2}".PadRight(67) + "║");
        Console.WriteLine($"║  P75:         {results.Results.Latency.P75:F2}".PadRight(67) + "║");
        Console.WriteLine($"║  P90:         {results.Results.Latency.P90:F2}".PadRight(67) + "║");
        Console.WriteLine($"║  P95:         {results.Results.Latency.P95:F2}".PadRight(67) + "║");
        Console.WriteLine($"║  P99:         {results.Results.Latency.P99:F2}".PadRight(67) + "║");
        Console.ForegroundColor = ConsoleColor.Magenta;
        Console.WriteLine($"║  P99.9:       {results.Results.Latency.P999:F2}".PadRight(67) + "║");
        Console.ResetColor();

        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine("╚══════════════════════════════════════════════════════════════════╝");
        Console.ResetColor();
        Console.WriteLine();
    }
}
