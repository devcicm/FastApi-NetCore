namespace FastApi_NetCore.Core.Interfaces.Results
{
    public interface IOperationResult
    {
        bool IsSuccess { get; }
        string? ErrorMessage { get; }
        string? CorrelationId { get; }
        IReadOnlyList<string> Errors { get; }
    }

    public interface IOperationResult<out T> : IOperationResult
    {
        T? Data { get; }
    }
}
