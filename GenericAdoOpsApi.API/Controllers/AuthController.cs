using Microsoft.AspNetCore.Mvc;
using GenericAdoOpsApi.API.Models;
using GenericAdoOpsApi.API.Services;
using GenericAdoOpsApi.API.Middlewares;

namespace GenericAdoOpsApi.API.Controllers;

[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController : ControllerBase
{
    private readonly JwtTokenFactory _factory;
    private readonly UserManagementTokenStore _tokens;

    public AuthController(JwtTokenFactory factory, UserManagementTokenStore tokens)
    {
        _factory = factory;
        _tokens = tokens;
    }

    // Optional manual refresh endpoint (same logic as middleware, but explicit).
    // POST /api/v1/auth/refresh
    // Body: { expiredAccessToken, refreshToken }
    [HttpPost("refresh")]
    public async Task<IActionResult> Refresh([FromBody] RefreshRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.ExpiredAccessToken) || string.IsNullOrWhiteSpace(req.RefreshToken))
            return BadRequest("expiredAccessToken and refreshToken are required.");

        var principal = _factory.GetPrincipalFromExpiredToken(req.ExpiredAccessToken);
        var sid = principal?.FindFirst(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sid)?.Value;
        if (!int.TryParse(sid, out var userId) || userId <= 0)
            return Unauthorized("Invalid token: missing sid.");

        var ok = await _tokens.ValidateRefreshTokenAsync(userId, req.RefreshToken, ct);
        if (!ok) return Unauthorized("Invalid refresh token.");

        var newAccess = await _factory.CreateAccessTokenLikeUserManagementAsync(userId, ct);
        var newRefresh = _factory.CreateRefreshToken();

        await _tokens.UpsertTokensAsync(userId, newAccess, newRefresh, ct);

        // return in body + headers (same convention)
        Response.Headers["AccessToken"] = newAccess;
        Response.Headers[JwtRefreshMiddleware.RefreshHeaderName] = newRefresh;

        return Ok(new { AccessToken = newAccess, RefreshToken = newRefresh });
    }
}
