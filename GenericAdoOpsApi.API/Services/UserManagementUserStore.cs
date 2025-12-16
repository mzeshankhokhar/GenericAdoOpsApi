using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;
using GenericAdoOpsApi.API.Settings;

namespace GenericAdoOpsApi.API.Services;

public sealed class UserManagementUserStore
{
    private readonly string _cs;
    private readonly UserValidationSettings _settings;

    public UserManagementUserStore(IConfiguration cfg, IOptions<UserValidationSettings> settings)
    {
        _cs = cfg.GetConnectionString("UserManagementDb") ?? throw new InvalidOperationException("ConnectionStrings:UserManagementDb missing.");
        _settings = settings.Value;
    }

    public async Task<bool> UserExistsAsync(int userId, CancellationToken ct = default)
    {
        var sql = $"SELECT TOP (1) 1 FROM [{_settings.UsersTable}] WITH (NOLOCK) WHERE [{_settings.UserIdColumn}] = @UserId;";

        await using var conn = new SqlConnection(_cs);
        await conn.OpenAsync(ct);

        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@UserId", userId);

        var obj = await cmd.ExecuteScalarAsync(ct);
        return obj != null;
    }

    public async Task<(int Id, string Email, string UserName)> GetBasicUserAsync(int userId, CancellationToken ct = default)
    {
        const string sql = @"
SELECT TOP (1) Id, Email, UserName
FROM Users WITH (NOLOCK)
WHERE Id = @UserId;
";
        await using var conn = new SqlConnection(_cs);
        await conn.OpenAsync(ct);

        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@UserId", userId);

        await using var r = await cmd.ExecuteReaderAsync(ct);
        if (!await r.ReadAsync(ct)) throw new InvalidOperationException("User not found.");

        return (r.GetInt32(0), r.IsDBNull(1) ? "" : r.GetString(1), r.IsDBNull(2) ? "" : r.GetString(2));
    }

    public async Task<List<(string Type, string Value)>> GetUserClaimsAsync(int userId, CancellationToken ct = default)
    {
        // Mirrors your UserManagement TokenService logic:
        // userClaims = user.UserRoles.SelectMany(r => r.Role.RoleClaims.Select(rc => rc.Claim))
        const string sql = @"
SELECT c.[Type], c.[Value]
FROM UserRoles ur
JOIN RoleClaims rc ON rc.RoleId = ur.RoleId
JOIN Claims c ON c.Id = rc.ClaimId
WHERE ur.UserId = @UserId;
";

        var result = new List<(string Type, string Value)>();

        await using var conn = new SqlConnection(_cs);
        await conn.OpenAsync(ct);

        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@UserId", userId);

        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
        {
            var type = r.IsDBNull(0) ? "" : r.GetString(0);
            var value = r.IsDBNull(1) ? "" : r.GetString(1);
            if (!string.IsNullOrWhiteSpace(type))
                result.Add((type, value));
        }

        return result;
    }
}
