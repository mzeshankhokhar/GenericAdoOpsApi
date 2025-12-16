using System.IdentityModel.Tokens.Jwt;
using Microsoft.Extensions.Options;
using GenericAdoOpsApi.API.Services;
using GenericAdoOpsApi.API.Settings;

namespace GenericAdoOpsApi.API.Middlewares;

public sealed class UserValidationMiddleware : IMiddleware
{
    private readonly UserManagementUserStore _users;
    private readonly UserValidationSettings _settings;

    public UserValidationMiddleware(UserManagementUserStore users, IOptions<UserValidationSettings> settings)
    {
        _users = users;
        _settings = settings.Value;
    }

    public async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        if (!_settings.Enabled)
        {
            await next(context);
            return;
        }

        // Only validate for authenticated calls (otherwise let controllers decide)
        if (context.User?.Identity?.IsAuthenticated != true)
        {
            await next(context);
            return;
        }

        var sid = context.User.FindFirst(JwtRegisteredClaimNames.Sid)?.Value;
        if (!int.TryParse(sid, out var userId) || userId <= 0)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsync("Invalid token: missing sid.");
            return;
        }

        var exists = await _users.UserExistsAsync(userId, context.RequestAborted);
        if (!exists)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsync("User not found.");
            return;
        }

        await next(context);
    }
}
