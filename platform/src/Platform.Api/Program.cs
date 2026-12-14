using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;
using Platform.Api.Authorization;
using Platform.Api.ErrorHandling;
using Platform.Api.Identity;
using Platform.Application.Transfers;
using Platform.Infrastructure;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, services, configuration) => configuration
    .ReadFrom.Configuration(context.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console(new Serilog.Formatting.Json.JsonFormatter()));

// Section 10.2: bound request bodies.
builder.Services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(o => o.MultipartBodyLengthLimit = 16 * 1024);
builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = 16 * 1024);

builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

// One instance shared by the token issuer and the bearer validator - they must sign/validate with the same key.
var devRsaKeyProvider = new DevRsaKeyProvider();
builder.Services.AddSingleton(devRsaKeyProvider);
builder.Services.AddSingleton<DevTokenService>();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = DevTokenService.Issuer,
            ValidateAudience = true,
            ValidAudience = DevTokenService.Audience,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = devRsaKeyProvider.SigningKey
        };
    });
builder.Services.AddSingleton<IAuthorizationHandler, ScopeAuthorizationHandler>();
builder.Services.AddAuthorization(options => options.AddScopePolicies());

builder.Services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(ExecuteTransferCommand).Assembly));

var connectionString = builder.Configuration.GetConnectionString("Ledger")
    ?? Environment.GetEnvironmentVariable("LEDGER_CONNECTION_STRING")
    ?? "Host=localhost;Port=5432;Database=novapay;Username=ledger_app;Password=dev_password_change_me";
builder.Services.AddPlatformInfrastructure(connectionString);

builder.Services.AddScoped<Platform.Api.Services.IWalletsService, Platform.Api.Services.WalletsService>();
builder.Services.AddScoped<Platform.Api.Services.ITransfersService, Platform.Api.Services.TransfersService>();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo { Title = "Platform API", Version = "v1" });
    options.AddSecurityDefinition("Bearer", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = Microsoft.OpenApi.Models.SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = Microsoft.OpenApi.Models.ParameterLocation.Header
    });
    options.AddSecurityRequirement(new Microsoft.OpenApi.Models.OpenApiSecurityRequirement
    {
        {
            new Microsoft.OpenApi.Models.OpenApiSecurityScheme
            {
                Reference = new Microsoft.OpenApi.Models.OpenApiReference { Type = Microsoft.OpenApi.Models.ReferenceType.SecurityScheme, Id = "Bearer" }
            },
            Array.Empty<string>()
        }
    });
});

var app = builder.Build();

app.UseExceptionHandler();

app.Use(async (context, next) =>
{
    var correlationId = context.Request.Headers.TryGetValue(Platform.Shared.Correlation.CorrelationId.HeaderName, out var header)
        ? header.ToString()
        : Platform.Shared.Correlation.CorrelationId.NewId();
    context.Response.Headers[Platform.Shared.Correlation.CorrelationId.HeaderName] = correlationId;
    using (Serilog.Context.LogContext.PushProperty("CorrelationId", correlationId))
    {
        await next();
    }
});

app.UseAuthentication();
app.UseAuthorization();

app.UseSwagger(options => options.RouteTemplate = "openapi/{documentName}.json");
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/openapi/v1.json", "Platform API v1");
    options.RoutePrefix = "docs";
});

app.MapControllers();

app.Run();

public partial class Program;
