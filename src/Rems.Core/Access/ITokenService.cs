using Rems.Core.Domain;

namespace Rems.Core.Access;

public sealed record TokenRequest(
    AppUser User,
    IReadOnlyCollection<string> Roles,
    IReadOnlyCollection<string> Modules,
    IReadOnlyCollection<string> Permissions);

public sealed record TokenResult(string AccessToken, DateTimeOffset ExpiresAt, string TokenType = "Bearer");

public interface ITokenService
{
    TokenResult Create(TokenRequest request);
}

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "rems";
    public string Audience { get; set; } = "rems-web";
    public string SigningKey { get; set; } = "change-this-development-signing-key-minimum-32-characters";
    public int ExpiryMinutes { get; set; } = 480;
}
