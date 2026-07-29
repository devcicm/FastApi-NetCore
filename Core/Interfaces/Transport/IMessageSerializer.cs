namespace FastApi_NetCore.Core.Interfaces.Transport
{
    public interface IMessageSerializer
    {
        string Serialize<T>(T message);
        T? Deserialize<T>(string data);
        object? Deserialize(string data, Type targetType);
        bool CanSerialize(Type type);
    }
}
