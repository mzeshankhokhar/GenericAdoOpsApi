using System.Data;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;
using GenericAdoOpsApi.API.Settings;

namespace GenericAdoOpsApi.API.Services;

public sealed class OperationExecutor
{
    private static readonly Regex SafeOperation = new(@"^[A-Za-z][A-Za-z0-9_]*$", RegexOptions.Compiled);

    private readonly string _cs;
    private readonly DbOperationSettings _settings;

    public OperationExecutor(IConfiguration cfg, IOptions<DbOperationSettings> settings)
    {
        _cs = cfg.GetConnectionString("AppDb") ?? throw new InvalidOperationException("ConnectionStrings:AppDb missing.");
        _settings = settings.Value;
    }

    public async Task<string> ExecuteAsync(string operationName, int userId, string? json, bool compress = false, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(operationName) || !SafeOperation.IsMatch(operationName))
            throw new ArgumentException("Invalid operationName. Allowed: letters/numbers/underscore, must start with a letter.");

        var proc = $"{_settings.ProcedurePrefix}{operationName}{_settings.ProcedureSuffix}";
        var fullProcName = string.IsNullOrWhiteSpace(_settings.Schema)
            ? $"[{proc}]"
            : $"[{_settings.Schema}].[{proc}]";

        await using var conn = new SqlConnection(_cs);
        await conn.OpenAsync(ct);

        await using var cmd = new SqlCommand(fullProcName, conn)
        {
            CommandType = CommandType.StoredProcedure,
            CommandTimeout = 120
        };

        // Required params (as per your ask)
        cmd.Parameters.Add(new SqlParameter(_settings.UserIdParameterName, SqlDbType.Int) { Value = userId });
        cmd.Parameters.Add(new SqlParameter(_settings.JsonParameterName, SqlDbType.NVarChar, -1)
        {
            Value = string.IsNullOrWhiteSpace(json) ? (object)DBNull.Value : json!
        });

        // Optional @Compress if your SP supports it
        if (!string.IsNullOrWhiteSpace(_settings.CompressParameterName))
        {
            cmd.Parameters.Add(new SqlParameter(_settings.CompressParameterName, SqlDbType.Bit) { Value = compress });
        }

        await using var reader = await cmd.ExecuteReaderAsync(CommandBehavior.SingleResult, ct);

        if (!await reader.ReadAsync(ct))
            return "";

        // Prefer a named column like your sample: SELECT ... as API_Response
        int ordinal;
        try
        {
            ordinal = reader.GetOrdinal(_settings.ReturnColumnName);
        }
        catch
        {
            ordinal = 0;
        }

        var val = reader.GetValue(ordinal);

        return val switch
        {
            DBNull => "",
            byte[] bytes => SqlJsonHelper.DecompressGzipToString(bytes),
            string s => s,
            _ => val.ToString() ?? ""
        };
    }

    public static string SerializeJsonElement(JsonElement payload) =>
        JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = false });
}
