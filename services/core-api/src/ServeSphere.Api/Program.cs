using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using StackExchange.Redis;
using ServeSphere.Application;
using ServeSphere.Application.Authentication;
using ServeSphere.Infrastructure;
using ServeSphere.Api;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHealthChecks();
builder.Services.AddCors(options =>
{
    var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
        ?? ["http://localhost:5173"];
    options.AddPolicy("AdminWeb", policy => policy.WithOrigins(origins)
        .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE")
        .WithHeaders("Authorization", "Content-Type", "Idempotency-Key",
            "X-Requested-With", "X-SignalR-User-Agent")
        .AllowCredentials());
});
builder.Services.AddSignalR();
builder.Services.AddSingleton<IOrderUpdatePublisher, SignalROrderUpdatePublisher>();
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
builder.Services.AddStackExchangeRedisCache(_ => { });
builder.Services.AddOptions<Microsoft.Extensions.Caching.StackExchangeRedis.RedisCacheOptions>()
    .Configure<IConfiguration>((options, configuration) =>
    {
        var redis = configuration.GetSection("Redis");
        var host = redis["Host"];
        var port = redis.GetValue<int?>("Port");
        var password = redis["Password"];
        if (builder.Environment.IsProduction() &&
            (string.IsNullOrWhiteSpace(host) || port is null or < 1 or > 65535 || string.IsNullOrWhiteSpace(password)))
        {
            throw new InvalidOperationException("Redis:Host, Redis:Port and Redis:Password are required.");
        }

        options.ConfigurationOptions = new ConfigurationOptions
        {
            EndPoints = { { host ?? "localhost", port ?? 6379 } },
            Password = password,
            AbortOnConnectFail = false,
            BacklogPolicy = BacklogPolicy.FailFast,
            ConnectRetry = 1,
            ConnectTimeout = 1000,
            SyncTimeout = 1000
        };
    })
    .ValidateOnStart();
builder.Services.AddSingleton<TenantMenuCache>();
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
        options.Events.OnMessageReceived = context =>
        {
            var request = context.Request;
            if (request.Path == OrdersHub.Route && context.HttpContext.WebSockets.IsWebSocketRequest
                && request.Query.TryGetValue("access_token", out var token) && token.Count == 1)
            {
                context.Token = token[0];
            }
            return Task.CompletedTask;
        };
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
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("guest", context => System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions
        {
            PermitLimit = 10,
            Window = TimeSpan.FromMinutes(1)
        }));
});
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("MenuAdmin", policy => policy.RequireRole("Owner", "Manager"));
    options.AddPolicy("OrderCreate", policy => policy.RequireRole("Customer", "Staff"));
    options.AddPolicy("HubTenant", policy => policy.RequireAssertion(context =>
        Guid.TryParse(context.User.FindFirst("tenant_id")?.Value, out var tenant) && tenant != Guid.Empty));
    options.AddPolicy("OrderRead", policy => policy.RequireRole("Customer", "Staff", "Manager", "Owner"));
    options.AddPolicy("OrderStatusUpdate", policy => policy.RequireRole("Customer", "Staff", "Manager", "Owner"));
});

var app = builder.Build();

app.MapHealthChecks("/health");
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
app.UseCors("AdminWeb");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapAuthEndpoints();
app.MapMenuEndpoints();
app.MapOrderEndpoints();
app.MapHub<OrdersHub>(OrdersHub.Route, options => options.CloseOnAuthenticationExpiration = true)
    .RequireAuthorization("OrderRead", "HubTenant");
if (app.Environment.IsDevelopment())
{
    app.MapDevelopmentSeedEndpoint();
}

app.Run();

public partial class Program { }
