using System.Security.Claims;
using Rems.SharedKernel.Abstractions;

namespace Rems.Api.Security;

public sealed class HttpContextCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private HttpContext? Context => accessor.HttpContext;

    public Guid? UserId
    {
        get
        {
            var value = Context?.User.FindFirstValue(ClaimTypes.NameIdentifier)
                        ?? Context?.User.FindFirstValue("sub");
            return Guid.TryParse(value, out var id) ? id : null;
        }
    }

    public string? Email => Context?.User.FindFirstValue(ClaimTypes.Email);
    public string? DisplayName => Context?.User.FindFirstValue(ClaimTypes.Name);
    public bool IsAuthenticated => Context?.User.Identity?.IsAuthenticated ?? false;
    public string? IpAddress => Context?.Connection.RemoteIpAddress?.ToString();
    public string? UserAgent => Context?.Request.Headers.UserAgent.ToString();
    public string? CorrelationId => Context?.TraceIdentifier;
}
