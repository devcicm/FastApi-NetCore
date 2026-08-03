using FastApi_NetCore.Tests.StressTestClient;
using FastApi_NetCore.Tests.StressTestClient.Models;
using FastApi_NetCore.Tests.StressTestClient.Output;
using Spectre.Console;

var config = new StressTestConfig
{
    TargetRps = 1000,
    DurationSeconds = 60,
    BaseUrl = "http://localhost:15100",
    TenantId = "tenant_001",
    ClientCount = 64,
    BatchSize = 1
};

for (int i = 0; i < args.Length; i++)
{
    switch (args[i].ToLower())
    {
        case "-r":
        case "--rps":
            if (i + 1 < args.Length) config.TargetRps = int.Parse(args[++i]);
            break;
        case "-d":
        case "--duration":
            if (i + 1 < args.Length) config.DurationSeconds = int.Parse(args[++i]);
            break;
        case "-u":
        case "--url":
            if (i + 1 < args.Length) config.BaseUrl = args[++i];
            break;
        case "-t":
        case "--tenant":
            if (i + 1 < args.Length) config.TenantId = args[++i];
            break;
        case "-o":
        case "--output":
            if (i + 1 < args.Length) config.JsonOutputPath = args[++i];
            break;
        case "-w":
        case "--warmup-rps":
            if (i + 1 < args.Length) config.WarmupRps = int.Parse(args[++i]);
            break;
        case "--warmup-duration":
            if (i + 1 < args.Length) config.WarmupDurationSeconds = int.Parse(args[++i]);
            break;
        case "-c":
        case "--clients":
            if (i + 1 < args.Length) config.ClientCount = int.Parse(args[++i]);
            break;
        case "-b":
        case "--batch-size":
            if (i + 1 < args.Length) config.BatchSize = int.Parse(args[++i]);
            break;
        case "--burst":
            config.BurstMode = true;
            break;
        case "--burst-interval":
            if (i + 1 < args.Length) config.BurstIntervalMs = int.Parse(args[++i]);
            break;
        case "--burst-size":
            if (i + 1 < args.Length) config.BurstSize = int.Parse(args[++i]);
            break;
        case "--insecure":
            config.Insecure = true;
            break;
        case "-q":
        case "--quiet":
            config.QuietMode = true;
            break;
        case "--email":
            if (i + 1 < args.Length) config.Email = args[++i];
            break;
        case "--password":
            if (i + 1 < args.Length) config.Password = args[++i];
            break;
    }
}

if (config.QuietMode)
{
    Console.WriteLine("FastApi NetCore Stress Test Client");
    Console.WriteLine();
    Console.WriteLine("Configuration:");
    Console.WriteLine($"  Target RPS:      {config.TargetRps:N0}");
    Console.WriteLine($"  Duration:       {config.DurationSeconds}s");
    Console.WriteLine($"  Clients:        {config.ClientCount}");
    Console.WriteLine($"  Batch Size:     {config.BatchSize}");
    Console.WriteLine($"  Base URL:       {config.BaseUrl}");
    Console.WriteLine($"  Warmup RPS:     {config.WarmupRps}");
    if (config.BurstMode)
    {
        Console.WriteLine($"  Burst Mode:     {config.BurstSize} requests every {config.BurstIntervalMs}ms");
    }
    Console.WriteLine();
}
else
{
    AnsiConsole.MarkupLine("[bold cyan]FastApi NetCore Stress Test Client[/]");
    AnsiConsole.WriteLine();

    AnsiConsole.WriteLine($"[yellow]Configuration:[/]");
    AnsiConsole.WriteLine($"  Target RPS:      {config.TargetRps:N0}");
    AnsiConsole.WriteLine($"  Duration:       {config.DurationSeconds}s");
    AnsiConsole.WriteLine($"  Clients:        {config.ClientCount}");
    AnsiConsole.WriteLine($"  Batch Size:     {config.BatchSize}");
    AnsiConsole.WriteLine($"  Base URL:       {config.BaseUrl}");
    AnsiConsole.WriteLine($"  Warmup RPS:     {config.WarmupRps}");
    if (config.BurstMode)
    {
        AnsiConsole.WriteLine($"  Burst Mode:     {config.BurstSize} requests every {config.BurstIntervalMs}ms");
    }
    AnsiConsole.WriteLine();
}

StressTestResults? results = null;

try
{
    using var runner = await StressRunner.CreateAsync(config);
    results = await runner.RunAsync();
}
catch (OperationCanceledException)
{
    if (config.QuietMode) Console.WriteLine("Test cancelled by user");
    else AnsiConsole.MarkupLine("[yellow]Test cancelled by user[/]");
    return;
}
catch (Exception ex)
{
    if (config.QuietMode) { Console.WriteLine($"Error during test: {ex}"); }
    else { AnsiConsole.MarkupLine($"[red]Error during test: {ex.Message}[/]"); Console.WriteLine(ex.StackTrace); }
    return;
}

if (!config.QuietMode) try { Console.Clear(); } catch { }
ConsoleExporter.Export(results);

if (!string.IsNullOrEmpty(config.JsonOutputPath))
{
    await JsonExporter.ExportAsync(results, config.JsonOutputPath);
}
