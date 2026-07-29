using System.Text.Json;

namespace FastApi_NetCore.Core.Contracts.Models
{
    public interface ITagCollection
    {
        string? GetString(string key);
        int GetInt32(string key);
        long GetInt64(string key);
        double GetDouble(string key);
        bool GetBoolean(string key);
        bool ContainsKey(string key);
        JsonElement GetElement(string key);
        IEnumerable<string> Keys { get; }
        int Count { get; }
    }
}
