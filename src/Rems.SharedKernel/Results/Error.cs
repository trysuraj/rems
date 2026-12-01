namespace Rems.SharedKernel.Results;

public sealed record Error(string Code, string Message, string? Field = null)
{
    public static readonly Error None = new(string.Empty, string.Empty);

    public static Error Validation(string field, string message) => new("validation.failed", message, field);
    public static Error NotFound(string message) => new("not_found", message);
    public static Error Conflict(string message) => new("conflict", message);
    public static Error Forbidden(string message) => new("forbidden", message);
    public static Error Unauthorized(string message) => new("unauthorized", message);
    public static Error Domain(string code, string message) => new(code, message);
}
