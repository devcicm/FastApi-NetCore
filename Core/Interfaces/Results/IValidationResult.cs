namespace FastApi_NetCore.Core.Interfaces.Results
{
    public interface IValidationResult
    {
        bool IsValid { get; }
        string? ErrorMessage { get; }
        IReadOnlyList<ValidationError> Errors { get; }
    }

    public interface IValidationResult<out T> : IValidationResult
    {
        T? Value { get; }
    }

    public readonly struct ValidationError
    {
        public string Field { get; }
        public string Message { get; }
        public string? Code { get; }

        public ValidationError(string field, string message, string? code = null)
        {
            Field = field;
            Message = message;
            Code = code;
        }
    }
}
