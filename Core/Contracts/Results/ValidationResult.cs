using FastApi_NetCore.Core.Interfaces.Results;

namespace FastApi_NetCore.Core.Contracts.Results
{
    public class ValidationResult : IValidationResult
    {
        public bool IsValid { get; protected set; }
        public string? ErrorMessage { get; protected set; }
        public IReadOnlyList<ValidationError> Errors { get; protected set; } = Array.Empty<ValidationError>();

        protected ValidationResult() { }

        public static ValidationResult Success()
            => new() { IsValid = true };

        public static ValidationResult Failure(string field, string message, string? code = null)
            => new()
            {
                IsValid = false,
                ErrorMessage = message,
                Errors = new[] { new ValidationError(field, message, code) }
            };

        public static ValidationResult Failure(IEnumerable<ValidationError> errors)
        {
            var errorsList = errors.ToList();
            return new ValidationResult
            {
                IsValid = false,
                ErrorMessage = string.Join("; ", errorsList.Select(e => e.Message)),
                Errors = errorsList
            };
        }
    }

    public class ValidationResult<T> : ValidationResult, IValidationResult<T>
    {
        public T? Value { get; protected set; }

        protected ValidationResult() { }

        public static ValidationResult<T> Success(T value)
        {
            var result = new ValidationResult<T>();
            result.IsValid = true;
            result.Value = value;
            return result;
        }

        public new static ValidationResult<T> Failure(string field, string message, string? code = null)
        {
            var result = new ValidationResult<T>();
            result.IsValid = false;
            result.ErrorMessage = message;
            result.Errors = new[] { new ValidationError(field, message, code) };
            return result;
        }
    }
}
