using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Rems.Core.Access;
using Rems.SharedKernel.Abstractions;

namespace Rems.Infrastructure.Security;

public sealed class JwtTokenService(IOptions<JwtOptions> options, IClock clock) : ITokenService
{
    private readonly JwtOptions _options = options.Value;

    public TokenResult Create(TokenRequest request)
    {
        var issuedAt = clock.UtcNow;
        var expiresAt = issuedAt.AddMinutes(_options.ExpiryMinutes);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, request.User.Id.ToString()),
            new(ClaimTypes.NameIdentifier, request.User.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, request.User.Email),
            new(ClaimTypes.Email, request.User.Email),
            new(ClaimTypes.Name, request.User.DisplayName),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
            new("isSystemAdmin", request.User.IsSystemAdmin.ToString().ToLowerInvariant())
        };

        claims.AddRange(request.Roles.Select(role => new Claim(ClaimTypes.Role, role)));
        claims.AddRange(request.Modules.Select(module => new Claim("module", module)));

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.SigningKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _options.Issuer,
            audience: _options.Audience,
            claims: claims,
            notBefore: issuedAt.UtcDateTime,
            expires: expiresAt.UtcDateTime,
            signingCredentials: credentials);

        var handler = new JwtSecurityTokenHandler();
        return new TokenResult(handler.WriteToken(token), expiresAt);
    }
}
