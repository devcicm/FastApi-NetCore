namespace FastApi_NetCore.Core.Interfaces.Observability
{
    public interface IOperationContext
    {
        string OperationId { get; }
        string? CorrelationId { get; }
        string? TraceId { get; }
        DateTimeOffset StartedAt { get; }
        IReadOnlyDictionary<string, object> Properties { get; }
        void SetProperty(string key, object value);
        bool TryGetProperty(string key, out object? value);
        IDisposable Scoped();
    }
}
