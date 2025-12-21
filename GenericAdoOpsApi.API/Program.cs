using System.Net;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using GenericAdoOpsApi.API.Middlewares;
using GenericAdoOpsApi.API.Services;
using GenericAdoOpsApi.API.Settings;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();

builder.Services.Configure<JwtSettings>(builder.Configuration.GetSection("JwtSettings"));
builder.Services.Configure<DbOperationSettings>(builder.Configuration.GetSection("DbOperation"));
builder.Services.Configure<UserValidationSettings>(builder.Configuration.GetSection("UserValidation"));

var jwt = builder.Configuration.GetSection("JwtSettings").Get<JwtSettings>()
          ?? throw new InvalidOperationException("JwtSettings missing.");
var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Secret));

/* ✅ IMPORTANT: Bind to LAN like UserManagement (HTTP only for dev) */
builder.WebHost.ConfigureKestrel(options =>
{
    // Use ONE HTTP port for LAN (pick 2858 or 2859 — just be consistent)
    options.Listen(IPAddress.Any, 2858);
});

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = signingKey,
        ValidateIssuer = false,
        ValidateAudience = false,
        ClockSkew = TimeSpan.Zero
    };
});

builder.Services.AddAuthorization();

// ADO services
builder.Services.AddSingleton<JwtTokenFactory>();
builder.Services.AddSingleton<UserManagementTokenStore>();
builder.Services.AddSingleton<UserManagementUserStore>();
builder.Services.AddSingleton<OperationExecutor>();

builder.Services.AddTransient<JwtRefreshMiddleware>();
builder.Services.AddTransient<UserValidationMiddleware>();

// Swagger
if (builder.Configuration.GetValue<bool>("Swagger:Enabled"))
{
    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen(c =>
    {
        c.SwaggerDoc("v1", new OpenApiInfo { Title = "GenericAdoOpsApi", Version = "v1" });

        c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
        {
            In = ParameterLocation.Header,
            Name = "Authorization",
            Type = SecuritySchemeType.ApiKey,
            Scheme = "Bearer",
            BearerFormat = "JWT",
            Description = "Authorization: Bearer {AccessToken}"
        });

        c.AddSecurityDefinition("RefreshToken", new OpenApiSecurityScheme
        {
            In = ParameterLocation.Header,
            Name = "RefreshToken",
            Type = SecuritySchemeType.ApiKey,
            Description = "RefreshToken header (optional)."
        });

        c.AddSecurityRequirement(new OpenApiSecurityRequirement
        {
            {
                new OpenApiSecurityScheme
                {
                    Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
                },
                Array.Empty<string>()
            }
        });
    });
}

/* ✅ CORS like UserManagement */
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader());
});

var app = builder.Build();

app.UseCors("AllowAll"); // ✅ apply early

if (builder.Configuration.GetValue<bool>("Swagger:Enabled"))
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Middleware order
app.UseMiddleware<JwtRefreshMiddleware>();
app.UseAuthentication();
app.UseMiddleware<UserValidationMiddleware>();
app.UseAuthorization();

app.MapControllers();

app.Run();
