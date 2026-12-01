namespace Rems.SharedKernel.Abstractions;

public interface ICurrentUser
{
    Guid? UserId { get; }
    string? Email { get; }
    string? DisplayName { get; }
    bool IsAuthenticated { get; }
    string? IpAddress { get; }
    string? UserAgent { get; }
    string? CorrelationId { get; }
}

public sealed class AnonymousCurrentUser : ICurrentUser
{
    public Guid? UserId => null;
    public string? Email => null;
    public string? DisplayName => null;
    public bool IsAuthenticated => false;
    public string? IpAddress => null;
    public string? UserAgent => null;
    public string? CorrelationId => null;
}
