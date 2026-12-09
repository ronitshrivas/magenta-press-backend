namespace MagentaPress.Dtos.Common;

/// <summary>Uniform error body returned by controllers.</summary>
public class ApiError
{
    public string Error { get; set; } = string.Empty;
    public string? Detail { get; set; }
    public ApiError() { }
    public ApiError(string error, string? detail = null) { Error = error; Detail = detail; }
}
