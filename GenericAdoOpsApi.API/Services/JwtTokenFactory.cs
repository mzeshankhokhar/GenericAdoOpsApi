using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using GenericAdoOpsApi.API.Settings;

namespace GenericAdoOpsApi.API.Services;

public sealed class JwtTokenFactory
{
    private readonly JwtSettings _jwt;
    private readonly SymmetricSecurityKey _key;
    private readonly UserManagementUserStore _users;

    public JwtTokenFactory(IOptions<JwtSettings> jwt, UserManagementUserStore users)
    {
        _jwt = jwt.Value;
        _key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwt.Secret));
        _users = users;
    }

    public async Task<string> CreateAccessTokenLikeUserManagementAsync(int userId, CancellationToken ct = default)
    {
        var (id, email, userName) = await _users.GetBasicUserAsync(userId, ct);
        var extraClaims = await _users.GetUserClaimsAsync(userId, ct);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sid, id.ToString()),
            new(JwtRegisteredClaimNames.Email, email),
            new(ClaimTypes.Name, userName)
        };

        foreach (var c in extraClaims)
            claims.Add(new Claim(c.Type, c.Value));

        var creds = new SigningCredentials(_key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _jwt.Issuer,
            audience: _jwt.Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(_jwt.AccessTokenExpiryMinutes),
            signingCredentials: creds
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public string CreateRefreshToken()
    {
        var randomNumber = new byte[32];
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(randomNumber);
        return Convert.ToBase64String(randomNumber);
    }

    public ClaimsPrincipal? GetPrincipalFromExpiredToken(string token)
    {
        var tokenHandler = new JwtSecurityTokenHandler();

        try
        {
            var principal = tokenHandler.ValidateToken(token, new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = _key,
                ValidateIssuer = false,
                ValidateAudience = false,
                ValidateLifetime = false, // ignore expiry
                ClockSkew = TimeSpan.Zero
            }, out var validatedToken);

            if (validatedToken is JwtSecurityToken jwtToken)
            {
                var algOk = jwtToken.Header.Alg.Equals(SecurityAlgorithms.HmacSha256, StringComparison.InvariantCultureIgnoreCase);
                if (!algOk) return null;
            }

            return principal;
        }
        catch
        {
            return null;
        }
    }

    public bool IsExpired(string token)
    {
        var handler = new JwtSecurityTokenHandler();
        if (!handler.CanReadToken(token)) return true;
        var jwt = handler.ReadJwtToken(token);
        return jwt.ValidTo < DateTime.UtcNow;
    }
}
