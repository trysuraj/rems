namespace Rems.SharedKernel.Exceptions;

/// <summary>Raised when an aggregate invariant or business rule is violated.</summary>
public class DomainException : Exception
{
    public DomainException(string code, string message) : base(message) => Code = code;
    public string Code { get; }
}

public sealed class NotFoundException : DomainException
{
    public NotFoundException(string entity, object key)
        : base("not_found", $"{entity} '{key}' was not found.") { }
}

public sealed class ForbiddenException : DomainException
{
    public ForbiddenException(string message) : base("forbidden", message) { }
}

public sealed class UnauthorizedException : DomainException
{
    public UnauthorizedException(string message = "Authentication is required.") : base("unauthorized", message) { }
}

public sealed class ConflictException : DomainException
{
    public ConflictException(string message) : base("conflict", message) { }
}

public sealed class RequestValidationException : Exception
{
    public RequestValidationException(IReadOnlyDictionary<string, string[]> errors)
        : base("One or more validation errors occurred.") => Errors = errors;

    public IReadOnlyDictionary<string, string[]> Errors { get; }
}
