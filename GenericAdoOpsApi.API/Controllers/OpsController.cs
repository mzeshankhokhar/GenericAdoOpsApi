using System.IdentityModel.Tokens.Jwt;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using GenericAdoOpsApi.API.Models;
using GenericAdoOpsApi.API.Services;

namespace GenericAdoOpsApi.API.Controllers;

[ApiController]
[Route("api/v1")]
public sealed class OpsController : ControllerBase
{
    private readonly OperationExecutor _exec;

    public OpsController(OperationExecutor exec)
    {
        _exec = exec;
    }

    // POST /api/v1/ops/getUser
    // Body: any JSON object (forwarded to SQL as @JSON)
    [Authorize]
    [HttpPost("ops/{operationName}")]
    public async Task<IActionResult> Execute(string operationName, [FromBody] object? payload, CancellationToken ct)
    {
        var sid = User.FindFirst(JwtRegisteredClaimNames.Sid)?.Value;
        if (!int.TryParse(sid, out var userId) || userId <= 0)
            return Unauthorized("Invalid token: missing sid.");

        var json = payload is null ? null : System.Text.Json.JsonSerializer.Serialize(payload);
        var result = await _exec.ExecuteAsync(operationName, userId, json, compress: false, ct);

        if (SqlJsonHelper.LooksLikeJson(result))
            return Content(result, "application/json");

        return Ok(new { Result = result });
    }

    // POST /api/v1/execute
    // Body: { operationName, payload | rawJson, compress }
    [Authorize]
    [HttpPost("execute")]
    public async Task<IActionResult> ExecuteGeneric([FromBody] ExecuteRequest req, CancellationToken ct)
    {
        var operationName = req.OperationName;
        if (string.IsNullOrWhiteSpace(operationName))
            return BadRequest("operationName is required.");

        var sid = User.FindFirst(JwtRegisteredClaimNames.Sid)?.Value;
        if (!int.TryParse(sid, out var userId) || userId <= 0)
            return Unauthorized("Invalid token: missing sid.");

        var json = req.RawJson;
        if (string.IsNullOrWhiteSpace(json) && req.Payload.HasValue)
            json = OperationExecutor.SerializeJsonElement(req.Payload.Value);

        var result = await _exec.ExecuteAsync(operationName, userId, json, compress: req.Compress ?? false, ct);

        if (SqlJsonHelper.LooksLikeJson(result))
            return Content(result, "application/json");

        return Ok(new { Result = result });
    }
}
