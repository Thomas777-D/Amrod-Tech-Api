using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace Api.Infrastructure.Auth;

/// <summary>
/// Mock JWT authentication handler for development/testing when no Entra tenant is available.
/// In production: replace with Microsoft.Identity.Web AddMicrosoftIdentityWebApi().
///
/// DEVELOPMENT ONLY — controlled by "Auth:UseMockJwt": true in appsettings.
/// Mock tokens: pass header "Authorization: Bearer mock-{role}" e.g. "Bearer mock-admin"
/// </summary>
public class MockJwtAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue("Authorization", out var authHeader))
            return Task.FromResult(AuthenticateResult.NoResult());

        var token = authHeader.ToString().Replace("Bearer ", string.Empty);

        if (!token.StartsWith("mock-"))
            return Task.FromResult(AuthenticateResult.NoResult());

        var role = token["mock-".Length..].ToLower();

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, $"mock-user-{role}"),
            new(ClaimTypes.Name, $"Mock {role} User"),
            new("scope", GetScopesForRole(role)),
        };

        // Map mock role to app roles
        switch (role)
        {
            case "admin":
                claims.Add(new Claim(ClaimTypes.Role, AuthPolicies.AdminRole));
                claims.Add(new Claim(ClaimTypes.Role, AuthPolicies.WriteRole));
                claims.Add(new Claim(ClaimTypes.Role, AuthPolicies.ReadRole));
                break;
            case "writer":
                claims.Add(new Claim(ClaimTypes.Role, AuthPolicies.WriteRole));
                claims.Add(new Claim(ClaimTypes.Role, AuthPolicies.ReadRole));
                break;
            default: // reader
                claims.Add(new Claim(ClaimTypes.Role, AuthPolicies.ReadRole));
                break;
        }

        var identity = new ClaimsIdentity(claims, Scheme.Name);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, Scheme.Name);

        return Task.FromResult(AuthenticateResult.Success(ticket));
    }

    private static string GetScopesForRole(string role) => role switch
    {
        "admin"  => "Orders.Read Orders.Write Orders.Admin",
        "writer" => "Orders.Read Orders.Write",
        _        => "Orders.Read"
    };
}

public static class AuthPolicies
{
    public const string ReadRole   = "Orders.Read";
    public const string WriteRole  = "Orders.Write";
    public const string AdminRole  = "Orders.Admin";

    public const string ReadPolicy  = "RequiresRead";
    public const string WritePolicy = "RequiresWrite";
    public const string AdminPolicy = "RequiresAdmin";

    public static void AddPolicies(AuthorizationOptions options)
    {
        options.AddPolicy(ReadPolicy,  p => p.RequireRole(ReadRole));
        options.AddPolicy(WritePolicy, p => p.RequireRole(WriteRole));
        options.AddPolicy(AdminPolicy, p => p.RequireRole(AdminRole));
    }
}
