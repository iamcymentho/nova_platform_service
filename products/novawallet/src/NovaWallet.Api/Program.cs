using Microsoft.AspNetCore.Authentication.JwtBearer;
using NovaWallet.Api.ErrorHandling;
using NovaWallet.Application;
using NovaWallet.Infrastructure;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, services, configuration) => configuration
    .ReadFrom.Configuration(context.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console(new Serilog.Formatting.Json.JsonFormatter()));

builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = 16 * 1024);

builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

// Validates tokens issued by the platform's dev mock OIDC issuer via OIDC discovery (section 8.1).
var platformBaseUrl = builder.Configuration["Platform:BaseUrl"]
    ?? Environment.GetEnvironmentVariable("PLATFORM_BASE_URL")
    ?? "http://localhost:8080";

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.Authority = platformBaseUrl;
        options.RequireHttpsMetadata = false; // dev only - the platform is plain HTTP on the local Compose network
        options.TokenValidationParameters.ValidateAudience = true;
        options.TokenValidationParameters.ValidAudience = "novapay-platform";
        options.TokenValidationParameters.ClockSkew = TimeSpan.FromSeconds(30);
    });
builder.Services.AddAuthorization();

builder.Services.AddNovaWalletInfrastructure(new Uri(platformBaseUrl));
builder.Services.AddScoped<INovaWalletService, NovaWalletService>();

builder.Services.AddControllers();
builder.Services.AddOpenApi();

var app = builder.Build();

app.UseExceptionHandler();

app.Use(async (context, next) =>
{
    var correlationId = context.Request.Headers.TryGetValue("X-Correlation-Id", out var header)
        ? header.ToString()
        : Guid.NewGuid().ToString("n");
    context.Response.Headers["X-Correlation-Id"] = correlationId;
    using (Serilog.Context.LogContext.PushProperty("CorrelationId", correlationId))
    {
        await next();
    }
});

app.UseAuthentication();
app.UseAuthorization();

app.MapOpenApi("/openapi/v1.json");

app.MapControllers();

app.Run();

public partial class Program;
