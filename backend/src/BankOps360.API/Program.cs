using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using BankOps360.API.Middleware;
using BankOps360.API.Swagger;
using BankOps360.Infrastructure;
using BankOps360.Infrastructure.Persistence;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// Structured console logging through Serilog.
builder.Host.UseSerilog((context, config) => config
    .ReadFrom.Configuration(context.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console());

var provider = builder.Configuration["Database:Provider"] ?? "Postgres";
var rawConnectionString = builder.Configuration.GetConnectionString("DefaultConnection")
                          ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection is not configured. Set the ConnectionStrings__DefaultConnection environment variable.");
var connectionString = string.Equals(provider, "Sqlite", StringComparison.OrdinalIgnoreCase)
    ? rawConnectionString
    : ConnectionStringHelper.Normalize(rawConnectionString);

builder.Services.AddBankOps360(connectionString, provider);

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    options.InvalidModelStateResponseFactory = context =>
    {
        var errors = context.ModelState
            .Where(kv => kv.Value?.Errors.Count > 0)
            .ToDictionary(kv => kv.Key, kv => kv.Value!.Errors.Select(e => e.ErrorMessage).ToArray());

        return new BadRequestObjectResult(new ValidationProblemDetails(errors)
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "The request is not valid.",
            Detail = string.Join(" ", errors.SelectMany(e => e.Value).Distinct())
        });
    };
});

// Cookie and CSRF settings. Production (Vercel frontend -> Render backend) is cross-site,
// so the cookie and the antiforgery cookie use SameSite=None; Secure.
var isProduction = builder.Environment.IsProduction();
var sameSiteMode = ParseSameSite(builder.Configuration["CookieSettings:SameSite"], isProduction ? SameSiteMode.None : SameSiteMode.Lax);
var securePolicy = ParseSecurePolicy(builder.Configuration["CookieSettings:Secure"], isProduction ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest);

builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = "bankops360.auth";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = sameSiteMode;
    options.Cookie.SecurePolicy = securePolicy;
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;
    options.Events.OnRedirectToLogin = context =>
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return Task.CompletedTask;
    };
    options.Events.OnRedirectToAccessDenied = context =>
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    };
});

builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-XSRF-TOKEN";
    options.Cookie.Name = "XSRF-TOKEN";
    options.Cookie.HttpOnly = false; // Angular must read this cookie to copy it into the request header.
    options.Cookie.SameSite = sameSiteMode;
    options.Cookie.SecurePolicy = securePolicy;
});

// CORS restricted to the configured frontend origins (comma separated).
var allowedOrigins = (builder.Configuration["FRONTEND_URL"]
                      ?? builder.Configuration["Cors:AllowedOrigins"]
                      ?? "http://localhost:4200")
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
    {
        policy.WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
    });
});

// Rate limiting for sensitive endpoints (in-memory; sufficient for a single free-tier instance).
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("auth", httpContext => RateLimitPartition.GetFixedWindowLimiter(
        httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("sensitive", httpContext => RateLimitPartition.GetFixedWindowLimiter(
        httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 60, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.OnRejected = async (context, token) =>
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        context.HttpContext.Response.ContentType = "application/problem+json";
        await context.HttpContext.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = StatusCodes.Status429TooManyRequests,
            Title = "Too many requests",
            Detail = "The rate limit for this operation was reached. Wait a moment and try again."
        }, token);
    };
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "BankOps 360 API",
        Version = "v1",
        Description = "REST API for BankOps 360, a portfolio demonstration of a banking operations and payment exception management platform. " +
                      "All payments, customers and settlement records are synthetic and payment processing is simulated."
    });

    var xmlPath = Path.Combine(AppContext.BaseDirectory, "BankOps360.API.xml");
    if (File.Exists(xmlPath))
    {
        options.IncludeXmlComments(xmlPath);
    }

    options.AddSecurityDefinition("CookieAuth", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.ApiKey,
        In = ParameterLocation.Cookie,
        Name = "bankops360.auth",
        Description = "Authentication cookie issued by POST /api/v1/auth/login. For write operations also send the X-XSRF-TOKEN header obtained from GET /api/v1/auth/csrf."
    });
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "CookieAuth" } },
            Array.Empty<string>()
        }
    });

    options.SchemaFilter<SwaggerExamplesSchemaFilter>();
});

var app = builder.Build();

// Apply database schema and seed demonstration data on startup. Both steps are idempotent.
using (var scope = app.Services.CreateScope())
{
    var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("Startup");
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    if (app.Configuration.GetValue<bool>("Database:EnsureCreated"))
    {
        logger.LogInformation("Ensuring database schema with EnsureCreated (test configuration).");
        await db.Database.EnsureCreatedAsync();
    }
    else if (app.Configuration.GetValue<bool>("Database:ApplyMigrationsOnStartup", true))
    {
        logger.LogInformation("Applying database migrations.");
        await db.Database.MigrateAsync();
    }

    if (app.Configuration.GetValue<bool>("SeedDemoData", true))
    {
        await DbSeeder.SeedAsync(app.Services, app.Configuration, logger);
    }
}

// Render and similar platforms terminate HTTPS at the proxy and forward the original headers.
app.UseForwardedHeaders(new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
});

app.UseMiddleware<ExceptionHandlingMiddleware>();
app.UseSerilogRequestLogging();

app.UseSwagger();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/swagger/v1/swagger.json", "BankOps 360 API v1");
    options.DocumentTitle = "BankOps 360 API";
});

if (app.Environment.IsProduction())
{
    app.UseHttpsRedirection();
}

app.UseRouting();
app.UseCors("Frontend");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<CsrfValidationMiddleware>();

app.MapControllers();

app.MapGet("/health", async (AppDbContext db, CancellationToken ct) =>
    {
        var canConnect = await db.Database.CanConnectAsync(ct);
        var payload = new
        {
            status = canConnect ? "Healthy" : "Unhealthy",
            database = canConnect ? "Connected" : "Unavailable",
            timestampUtc = DateTime.UtcNow
        };

        return canConnect
            ? Results.Ok(payload)
            : Results.Json(payload, statusCode: StatusCodes.Status503ServiceUnavailable);
    })
    .AllowAnonymous()
    .WithName("Health")
    .Produces(StatusCodes.Status200OK)
    .Produces(StatusCodes.Status503ServiceUnavailable);

app.Run();

static SameSiteMode ParseSameSite(string? value, SameSiteMode fallback)
{
    return Enum.TryParse<SameSiteMode>(value, true, out var parsed) ? parsed : fallback;
}

static CookieSecurePolicy ParseSecurePolicy(string? value, CookieSecurePolicy fallback)
{
    return Enum.TryParse<CookieSecurePolicy>(value, true, out var parsed) ? parsed : fallback;
}

/// <summary>Exposed so integration tests can host the API with WebApplicationFactory.</summary>
public partial class Program
{
}
