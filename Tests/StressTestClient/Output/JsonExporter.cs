using System.Text.Json;
using FastApi_NetCore.Tests.StressTestClient.Models;

namespace FastApi_NetCore.Tests.StressTestClient.Output;

public static class JsonExporter
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public static async Task ExportAsync(StressTestResults results, string filePath)
    {
        var directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var json = JsonSerializer.Serialize(results, JsonOptions);
        await File.WriteAllTextAsync(filePath, json);

        Console.ForegroundColor = ConsoleColor.Green;
        Console.WriteLine($"Results exported to: {filePath}");
        Console.ResetColor();
    }

    public static string Serialize(StressTestResults results)
    {
        return JsonSerializer.Serialize(results, JsonOptions);
    }
}
