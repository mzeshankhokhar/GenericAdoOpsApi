using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;
using GenericAdoOpsApi.API.Settings;

namespace GenericAdoOpsApi.API.Services;

public sealed class UserManagementTokenStore
{
    private readonly string _cs;
    private readonly JwtSettings _jwt;

    public UserManagementTokenStore(IConfiguration cfg, IOptions<JwtSettings> jwt)
    {
        _cs = cfg.GetConnectionString("UserManagementDb") ?? throw new InvalidOperationException("ConnectionStrings:UserManagementDb missing.");
        _jwt = jwt.Value;
    }

    public async Task<bool> ValidateRefreshTokenAsync(int userId, string refreshToken, CancellationToken ct = default)
    {
        // Also enforces refresh expiry using Tokens.UpdatedDate/CreatedDate (best effort).
        const string sql = @"
            SELECT TOP (1) CreatedDate, UpdatedDate
            FROM Tokens WITH (NOLOCK)
            WHERE UserId = @UserId AND RefreshToken = @RefreshToken;
            ";

        await using var conn = new SqlConnection(_cs);
        await conn.OpenAsync(ct);

        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@UserId", userId);
        cmd.Parameters.AddWithValue("@RefreshToken", refreshToken);

        await using var r = await cmd.ExecuteReaderAsync(ct);
        if (!await r.ReadAsync(ct)) return false;

        var created = r.GetDateTime(0);
        DateTime? updated = r.IsDBNull(1) ? null : r.GetDateTime(1);
        var last = updated ?? created;

        if (_jwt.RefreshTokenExpiryDays > 0)
        {
            if (last < DateTime.UtcNow.AddDays(-_jwt.RefreshTokenExpiryDays))
                return false;
        }

        return true;
    }

    public async Task UpsertTokensAsync(int userId, string accessToken, string refreshToken, CancellationToken ct = default)
    {
        const string sql = @"
            IF EXISTS (SELECT 1 FROM Tokens WHERE UserId = @UserId)
            BEGIN
                UPDATE Tokens
                SET AccessToken = @AccessToken,
                    RefreshToken = @RefreshToken,
                    UpdatedDate = SYSUTCDATETIME()
                WHERE UserId = @UserId;
            END
            ELSE
            BEGIN
                INSERT INTO Tokens (AccessToken, RefreshToken, UserId, IsImpersonate, ImpersonateUserId, CreatedDate, UpdatedDate)
                VALUES (@AccessToken, @RefreshToken, @UserId, 0, NULL, SYSUTCDATETIME(), SYSUTCDATETIME());
            END
            ";

        await using var conn = new SqlConnection(_cs);
        await conn.OpenAsync(ct);

        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@UserId", userId);
        cmd.Parameters.AddWithValue("@AccessToken", accessToken);
        cmd.Parameters.AddWithValue("@RefreshToken", refreshToken);

        await cmd.ExecuteNonQueryAsync(ct);
    }
}
