namespace MagentaPress.Infrastructure;

/// <summary>
/// A domain error with an HTTP status and a stable machine-readable code. Services throw this;
/// the global exception middleware (see Infrastructure/ExceptionMiddleware.cs) turns it into a
/// clean JSON response. Codes mirror the storefront (NOT_FOUND, INVALID_TRANSITION, ...).
/// </summary>
public class AppException : Exception
{
    public int StatusCode { get; }
    public string Code { get; }

    public AppException(int statusCode, string code, string message) : base(message)
    {
        StatusCode = statusCode;
        Code = code;
    }

    public static AppException NotFound(string message = "Not found") => new(404, "NOT_FOUND", message);
    public static AppException Forbidden(string message = "Forbidden") => new(403, "FORBIDDEN", message);
    public static AppException Unauthorized(string message = "Unauthorized") => new(401, "UNAUTHORIZED", message);
    public static AppException Validation(string message) => new(422, "VALIDATION", message);
    public static AppException Conflict(string code, string message) => new(409, code, message);
    public static AppException BadRequest(string message) => new(400, "BAD_REQUEST", message);
}
