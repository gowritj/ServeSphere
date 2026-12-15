using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using ServeSphere.Application;
using ServeSphere.Application.Authentication;
using ServeSphere.Infrastructure;
using ServeSphere.Api;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHealthChecks();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo { Title = "ServeSphere API", Version = "v1" });
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Description = "JWT bearer token",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT"
    });
    options.OperationFilter<AuthorizeCheckOperationFilter>();
});
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<HttpContextTenantProvider>();
builder.Services.AddScoped<ITenantProvider>(services => services.GetRequiredService<HttpContextTenantProvider>());
builder.Services.AddScoped<ITenantSelection>(services => services.GetRequiredService<HttpContextTenantProvider>());
builder.Services.AddScoped<IPasswordService, PasswordService>();
builder.Services.AddSingleton<IAuthTokenService>(services =>
{
    var jwtKey = services.GetRequiredService<IConfiguration>()["Jwt:Key"]
        ?? throw new InvalidOperationException("JWT signing key 'Jwt:Key' is not configured.");
    return new JwtTokenService(jwtKey);
});
builder.Services.AddInfrastructure();
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer();
builder.Services
    .AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IConfiguration>((options, configuration) =>
    {
        var jwtKey = configuration["Jwt:Key"]
            ?? throw new InvalidOperationException("JWT signing key 'Jwt:Key' is not configured.");
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            ValidateIssuer = false,
            ValidateAudience = false,
            ValidateLifetime = true,
            RequireExpirationTime = true,
            ClockSkew = TimeSpan.Zero,
            NameClaimType = "sub",
            RoleClaimType = "role",
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256]
        };
    });
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("MenuAdmin", policy => policy.RequireRole("Owner", "Manager"));
});

var app = builder.Build();

app.MapHealthChecks("/health");
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
app.UseAuthentication();
app.UseAuthorization();
app.MapAuthEndpoints();
app.MapMenuEndpoints();
if (app.Environment.IsDevelopment())
{
    app.MapDevelopmentSeedEndpoint();
}

app.Run();

public partial class Program { }
