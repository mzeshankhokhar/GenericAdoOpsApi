using System.Text.Json;

namespace GenericAdoOpsApi.API.Models;

public sealed class ExecuteRequest
{
    // Optional: if you don't pass operationName in route.
    public string? OperationName { get; set; }

    // Any JSON payload you want to pass to SQL as @JSON
    public JsonElement? Payload { get; set; }

    // If you want to pass raw JSON string directly (no re-serialization).
    public string? RawJson { get; set; }

    // Optional; forwarded to SQL @Compress (0/1)
    public bool? Compress { get; set; }
}
