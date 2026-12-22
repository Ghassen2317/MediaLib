namespace Api.Services;

public enum ServiceErrorType
{
    Validation,
    NotFound,
    Conflict,
    Forbidden,
}

public record ServiceResult<T>(
    bool IsSuccess,
    T? Value = default,
    string? ErrorMessage = null,
    ServiceErrorType? ErrorType = null
)
{
    public static ServiceResult<T> Ok(T value) => new(true, value);

    public static ServiceResult<T> Fail(string message, ServiceErrorType errorType) =>
        new(false, default, message, errorType);
}
