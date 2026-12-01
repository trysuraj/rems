using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Components.Authorization;
using Rems.Web.Models;

namespace Rems.Web.Services;

public sealed class JwtAuthenticationStateProvider(TokenStore tokens) : AuthenticationStateProvider
{
    private static readonly AuthenticationState Anonymous =
        new(new ClaimsPrincipal(new ClaimsIdentity()));

    public override async Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        var token = await tokens.GetAsync();
        if (string.IsNullOrWhiteSpace(token)) return Anonymous;

        try
        {
            var claims = ParseClaims(token);
            var expiry = claims.FirstOrDefault(c => c.Type == "exp")?.Value;
            if (long.TryParse(expiry, out var seconds) &&
                DateTimeOffset.FromUnixTimeSeconds(seconds) <= DateTimeOffset.UtcNow)
            {
                await tokens.ClearAsync();
                return Anonymous;
            }

            var identity = new ClaimsIdentity(claims, "jwt", ClaimTypes.Name, ClaimTypes.Role);
            return new AuthenticationState(new ClaimsPrincipal(identity));
        }
        catch (Exception)
        {
            await tokens.ClearAsync();
            return Anonymous;
        }
    }

    public void NotifyChanged() => NotifyAuthenticationStateChanged(GetAuthenticationStateAsync());

    private static IEnumerable<Claim> ParseClaims(string jwt)
    {
        var parts = jwt.Split('.');
        if (parts.Length < 2) throw new FormatException("Malformed token.");

        var payload = parts[1].Replace('-', '+').Replace('_', '/');
        payload = payload.PadRight(payload.Length + (4 - payload.Length % 4) % 4, '=');
        var json = Encoding.UTF8.GetString(Convert.FromBase64String(payload));

        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var claims = new List<Claim>();

        foreach (var property in root.EnumerateObject())
        {
            switch (property.Name)
            {
                case "sub":
                    claims.Add(new Claim(ClaimTypes.NameIdentifier, property.Value.GetString() ?? string.Empty));
                    break;
                case "email":
                    claims.Add(new Claim(ClaimTypes.Email, property.Value.GetString() ?? string.Empty));
                    break;
                case "name":
                    claims.Add(new Claim(ClaimTypes.Name, property.Value.GetString() ?? string.Empty));
                    break;
                case "role":
                    AddValues(property.Value, value => claims.Add(new Claim(ClaimTypes.Role, value)));
                    break;
                case "module":
                    AddValues(property.Value, value => claims.Add(new Claim("module", value)));
                    break;
                case "exp":
                    claims.Add(new Claim("exp", property.Value.ToString()));
                    break;
            }
        }

        return claims;
    }

    private static void AddValues(JsonElement element, Action<string> add)
    {
        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                var value = item.GetString();
                if (!string.IsNullOrWhiteSpace(value)) add(value);
            }
        }
        else
        {
            var value = element.GetString();
            if (!string.IsNullOrWhiteSpace(value)) add(value);
        }
    }
}

public sealed class AuthService(
    ApiClient api,
    TokenStore tokens,
    JwtAuthenticationStateProvider authProvider,
    AppState state)
{
    public async Task<LoginResponse> LoginAsync(string email, string password)
    {
        var response = await api.PostAsync<LoginResponse>("/api/v1/auth/login", new { email, password });
        await tokens.SetAsync(response.AccessToken);
        state.SetBranding(response.Branding);
        authProvider.NotifyChanged();
        return response;
    }

    public async Task LogoutAsync()
    {
        await tokens.ClearAsync();
        state.Clear();
        authProvider.NotifyChanged();
    }
}
