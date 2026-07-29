using FastApi_NetCore.Core.Interfaces.Transport;
using System.Text.Json;

namespace FastApi_NetCore.Core.Contracts.Transport
{
    public class JsonMessageSerializer : IMessageSerializer
    {
        private readonly JsonSerializerOptions _options;

        public JsonMessageSerializer(JsonSerializerOptions? options = null)
        {
            _options = options ?? new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                WriteIndented = false
            };
        }

        public string Serialize<T>(T message)
        {
            return JsonSerializer.Serialize(message, _options);
        }

        public T? Deserialize<T>(string data)
        {
            if (string.IsNullOrEmpty(data))
                return default;

            return JsonSerializer.Deserialize<T>(data, _options);
        }

        public object? Deserialize(string data, Type targetType)
        {
            if (string.IsNullOrEmpty(data))
                return null;

            return JsonSerializer.Deserialize(data, targetType, _options);
        }

        public bool CanSerialize(Type type)
        {
            return true;
        }
    }
}
