namespace GenericAdoOpsApi.API.Settings;

public sealed class DbOperationSettings
{
    public string Schema { get; set; } = "";              // e.g. "api_v2"
    public string ProcedurePrefix { get; set; } = "sp_";  // e.g. "sp_"
    public string ProcedureSuffix { get; set; } = "";     // e.g. "_SettleUp"

    public string UserIdParameterName { get; set; } = "@UserId";
    public string JsonParameterName { get; set; } = "@JSON";
    public string CompressParameterName { get; set; } = "@Compress";

    public string ReturnColumnName { get; set; } = "API_Response";
}
