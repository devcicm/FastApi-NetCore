using System.Text.Json;

namespace FastApi_NetCore.Tests.StreamingTestClient
{
    public static class JsonExporter
    {
        public static async Task ExportAsync(StreamingTestResults results, string path)
        {
            var options = new JsonSerializerOptions
            {
                WriteIndented = true,
                Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
            };

            var json = JsonSerializer.Serialize(results, options);
            await File.WriteAllTextAsync(path, json);

            Console.WriteLine($"Results exported to: {path}");
        }
    }
}
