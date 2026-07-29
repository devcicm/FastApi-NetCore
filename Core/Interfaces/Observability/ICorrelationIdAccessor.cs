namespace FastApi_NetCore.Core.Interfaces.Observability
{
    public interface ICorrelationIdAccessor
    {
        string? CurrentCorrelationId { get; }
        string GetOrCreateCorrelationId();
        void SetCorrelationId(string correlationId);
        void Clear();
    }
}
