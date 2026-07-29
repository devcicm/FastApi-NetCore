using FastApi_NetCore.Core.Interfaces.Results;

namespace FastApi_NetCore.Core.Contracts.Results
{
    public class OperationResult : IOperationResult
    {
        public bool IsSuccess { get; protected set; }
        public string? ErrorMessage { get; protected set; }
        public string? CorrelationId { get; protected set; }
        public IReadOnlyList<string> Errors { get; protected set; } = Array.Empty<string>();

        protected OperationResult() { }

        public static OperationResult Success(string? correlationId = null)
            => new() { IsSuccess = true, CorrelationId = correlationId };

        public static OperationResult Failure(string errorMessage, string? correlationId = null)
            => new()
            {
                IsSuccess = false,
                ErrorMessage = errorMessage,
                CorrelationId = correlationId,
                Errors = new[] { errorMessage }
            };

        public static OperationResult Failure(IEnumerable<string> errors, string? correlationId = null)
        {
            var errorsList = errors.ToList();
            return new OperationResult
            {
                IsSuccess = false,
                ErrorMessage = errorsList.FirstOrDefault(),
                CorrelationId = correlationId,
                Errors = errorsList
            };
        }
    }

    public class OperationResult<T> : OperationResult, IOperationResult<T>
    {
        public T? Data { get; protected set; }

        protected OperationResult() { }

        public static OperationResult<T> Success(T data, string? correlationId = null)
            => new() { IsSuccess = true, Data = data, CorrelationId = correlationId };

        public new static OperationResult<T> Failure(string errorMessage, string? correlationId = null)
            => new()
            {
                IsSuccess = false,
                ErrorMessage = errorMessage,
                CorrelationId = correlationId,
                Errors = new[] { errorMessage }
            };

        public new static OperationResult<T> Failure(IEnumerable<string> errors, string? correlationId = null)
        {
            var errorsList = errors.ToList();
            return new OperationResult<T>
            {
                IsSuccess = false,
                ErrorMessage = errorsList.FirstOrDefault(),
                CorrelationId = correlationId,
                Errors = errorsList
            };
        }
    }
}
