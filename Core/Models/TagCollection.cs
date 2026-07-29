using FastApi_NetCore.Core.Contracts.Models;
using System.Text.Json;

namespace FastApi_NetCore.Core.Models
{
    public readonly struct TagCollection : ITagCollection
    {
        private readonly JsonElement _root;

        public TagCollection(JsonElement root)
        {
            _root = root;
        }

        public static TagCollection Empty => default;

        public static TagCollection FromDictionary(Dictionary<string, object>? dict)
        {
            if (dict == null || dict.Count == 0)
                return default;

            using var stream = new MemoryStream();
            using var writer = new Utf8JsonWriter(stream);
            writer.WriteStartObject();
            foreach (var kvp in dict)
            {
                writer.WritePropertyName(kvp.Key);
                if (kvp.Value is string s)
                    writer.WriteStringValue(s);
                else if (kvp.Value is int i)
                    writer.WriteNumberValue(i);
                else if (kvp.Value is long l)
                    writer.WriteNumberValue(l);
                else if (kvp.Value is double d)
                    writer.WriteNumberValue(d);
                else if (kvp.Value is bool b)
                    writer.WriteBooleanValue(b);
                else
                    writer.WriteStringValue(kvp.Value?.ToString());
            }
            writer.WriteEndObject();
            writer.Flush();
            stream.Position = 0;
            using var doc = JsonDocument.Parse(stream);
            return new TagCollection(doc.RootElement.Clone());
        }

        public string? GetString(string key)
        {
            if (!_root.TryGetProperty(key, out var element))
                return null;

            return element.ValueKind switch
            {
                JsonValueKind.String => element.GetString(),
                JsonValueKind.Number => element.GetRawText(),
                JsonValueKind.True => "true",
                JsonValueKind.False => "false",
                _ => element.GetRawText()
            };
        }

        public int GetInt32(string key)
        {
            if (!_root.TryGetProperty(key, out var element))
                return 0;

            return element.ValueKind switch
            {
                JsonValueKind.Number => element.GetInt32(),
                JsonValueKind.String when int.TryParse(element.GetString(), out var v) => v,
                _ => 0
            };
        }

        public long GetInt64(string key)
        {
            if (!_root.TryGetProperty(key, out var element))
                return 0;

            return element.ValueKind switch
            {
                JsonValueKind.Number => element.GetInt64(),
                JsonValueKind.String when long.TryParse(element.GetString(), out var v) => v,
                _ => 0
            };
        }

        public double GetDouble(string key)
        {
            if (!_root.TryGetProperty(key, out var element))
                return 0;

            return element.ValueKind switch
            {
                JsonValueKind.Number => element.GetDouble(),
                JsonValueKind.String when double.TryParse(element.GetString(), out var v) => v,
                _ => 0
            };
        }

        public bool GetBoolean(string key)
        {
            if (!_root.TryGetProperty(key, out var element))
                return false;

            return element.ValueKind switch
            {
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                JsonValueKind.String when bool.TryParse(element.GetString(), out var v) => v,
                JsonValueKind.Number => element.GetInt64() != 0,
                _ => false
            };
        }

        public bool ContainsKey(string key) => _root.TryGetProperty(key, out _);

        public JsonElement GetElement(string key)
        {
            return _root.TryGetProperty(key, out var element) ? element : default;
        }

        public IEnumerable<string> Keys
        {
            get
            {
                if (_root.ValueKind != JsonValueKind.Object)
                    yield break;

                foreach (var property in _root.EnumerateObject())
                {
                    yield return property.Name;
                }
            }
        }

        public int Count
        {
            get
            {
                if (_root.ValueKind != JsonValueKind.Object)
                    return 0;

                return _root.EnumerateObject().Count();
            }
        }

        public bool IsEmpty => _root.ValueKind != JsonValueKind.Object || !_root.EnumerateObject().Any();

        public override string ToString()
        {
            if (IsEmpty)
                return "{}";

            var sb = new System.Text.StringBuilder();
            sb.Append('{');
            var first = true;
            foreach (var prop in _root.EnumerateObject())
            {
                if (!first) sb.Append(", ");
                first = false;
                sb.Append(prop.Name).Append(": ").Append(prop.Value.GetRawText());
            }
            sb.Append('}');
            return sb.ToString();
        }
    }
}
