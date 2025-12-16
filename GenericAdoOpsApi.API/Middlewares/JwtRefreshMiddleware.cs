using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using GenericAdoOpsApi.API.Services;

namespace GenericAdoOpsApi.API.Middlewares;

public sealed class JwtRefreshMiddleware : IMiddleware
{
    public const string RefreshHeaderName = "RefreshToken";

    private readonly JwtTokenFactory _factory;
    private readonly UserManagementTokenStore _tokens;

    public JwtRefreshMiddleware(JwtTokenFactory factory, UserManagementTokenStore tokens)
    {
        _factory = factory;
        _tokens = tokens;
    }

    public async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        var auth = context.Request.Headers.Authorization.ToString();
        if (string.IsNullOrWhiteSpace(auth) || !auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            await next(context);
            return;
        }

        var accessToken = auth["Bearer ".Length..].Trim();
        if (string.IsNullOrWhiteSpace(accessToken))
        {
            await next(context);
            return;
        }

        // If token still valid, continue
        if (!_factory.IsExpired(accessToken))
        {
            await next(context);
            return;
        }

        // Token expired -> require refresh token header
        var refreshToken = context.Request.Headers[RefreshHeaderName].ToString();
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsync("AccessToken expired and RefreshToken header missing.");
            return;
        }

        // Extract userId from expired token
        var principal = _factory.GetPrincipalFromExpiredToken(accessToken);
        var sid = principal?.FindFirst(JwtRegisteredClaimNames.Sid)?.Value;

        if (!int.TryParse(sid, out var userId) || userId <= 0)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsync("Invalid token: missing sid.");
            return;
        }

        // Validate refresh token against UserManagement DB (Tokens table)
        var ok = await _tokens.ValidateRefreshTokenAsync(userId, refreshToken, context.RequestAborted);
        if (!ok)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsync("Invalid refresh token.");
            return;
        }

        // Create + store new tokens (same style as your UserManagement TokenService)
        var newAccess = await _factory.CreateAccessTokenLikeUserManagementAsync(userId, context.RequestAborted);
        var newRefresh = _factory.CreateRefreshToken();
        await _tokens.UpsertTokensAsync(userId, newAccess, newRefresh, context.RequestAborted);

        // Rewrite request Authorization header so normal JwtBearer auth succeeds
        context.Request.Headers.Authorization = $"Bearer {newAccess}";

        // Also return tokens in response headers (same pattern as your existing middleware)
        context.Response.OnStarting(() =>
        {
            context.Response.Headers["AccessToken"] = newAccess;
            context.Response.Headers[RefreshHeaderName] = newRefresh;
            return Task.CompletedTask;
        });

        await next(context);
    }
}
