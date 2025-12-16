namespace GenericAdoOpsApi.API.Models;

public sealed class RefreshRequest
{
    public string? ExpiredAccessToken { get; set; }
    public string? RefreshToken { get; set; }
}
