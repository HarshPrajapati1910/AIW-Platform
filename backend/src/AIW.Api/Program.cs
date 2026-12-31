using System.Text;
using AIW.Application.Common.Interfaces;
using AIW.Infrastructure.Identity;
using AIW.Application.Documents.Services;
using AIW.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;
using AIW.Application.Analysis.Services;
using Microsoft.IdentityModel.Tokens;
using AIW.Application.Interfaces;
using AIW.Api.Services;
using AIW.Infrastructure.Storage;
using Hangfire;
using AIW.Application.Services;
using AIW.Infrastructure.BackgroundJobs;
using AIW.Infrastructure.ExternalServices;
using System.Diagnostics;
using System.Security.Claims;
using Serilog;
using Serilog.Context;
using Serilog.Events;

var builder = WebApplication.CreateBuilder(args);
var repositoryRoot = RepositoryPaths.FindRoot(
    builder.Environment.ContentRootPath,
    AppContext.BaseDirectory,
    Directory.GetCurrentDirectory());
var backendLogDirectory = Path.Combine(repositoryRoot, "logs", "backend");
var frontendLogDirectory = Path.Combine(repositoryRoot, "logs", "frontend");
Directory.CreateDirectory(backendLogDirectory);
Directory.CreateDirectory(frontendLogDirectory);
var currentLogDate = DateTime.Now.ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture);
foreach (var logFile in new[]
{
    Path.Combine(backendLogDirectory, $"api-{currentLogDate}.log"),
    Path.Combine(backendLogDirectory, $"errors-{currentLogDate}.log"),
    Path.Combine(frontendLogDirectory, $"client-{currentLogDate}.log")
})
{
    using var file = File.Open(logFile, FileMode.OpenOrCreate, FileAccess.Write, FileShare.ReadWrite);
}

builder.Host.UseSerilog((context, services, loggerConfiguration) => loggerConfiguration
    .MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
    .MinimumLevel.Override("Microsoft.EntityFrameworkCore", LogEventLevel.Information)
    .MinimumLevel.Override("System.Net.Http.HttpClient", LogEventLevel.Information)
    .ReadFrom.Configuration(context.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext()
    .Enrich.WithProperty("Application", "AIW.Api")
    .WriteTo.Console()
    .WriteTo.File(
        Path.Combine(backendLogDirectory, "api-.log"),
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 30,
        shared: true,
        outputTemplate: "{Timestamp:O} [{Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}")
    .WriteTo.File(
        Path.Combine(backendLogDirectory, "errors-.log"),
        restrictedToMinimumLevel: LogEventLevel.Error,
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 30,
        shared: true,
        outputTemplate: "{Timestamp:O} [{Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}")
    .WriteTo.Logger(logger => logger
        .Filter.ByIncludingOnly(logEvent =>
            logEvent.Properties.TryGetValue("SourceContext", out var source) &&
            source.ToString().Trim('"') == "ClientDiagnostics")
        .WriteTo.File(
            Path.Combine(frontendLogDirectory, "client-.log"),
            rollingInterval: RollingInterval.Day,
            retainedFileCountLimit: 30,
            shared: true,
            outputTemplate: "{Timestamp:O} [{Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}")));

var aiServiceBaseUrl = builder.Configuration["AiService:BaseUrl"] ?? "http://localhost:8000";
var timeoutSeconds = builder.Configuration.GetValue<int>("AiService:TimeoutSeconds", 600);

// 1. Controller & validation configuration
builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddHttpClient<IAiServiceClient, AiServiceClient>(client =>
{
    client.BaseAddress = new Uri(aiServiceBaseUrl);
    client.Timeout = TimeSpan.FromSeconds(timeoutSeconds);
});
builder.Services.AddHttpClient<IAgentReviewClient, AgentReviewClient>(client =>
{
    client.BaseAddress = new Uri(aiServiceBaseUrl);
    client.Timeout = Timeout.InfiniteTimeSpan; 
});
builder.Services.AddHttpClient("AiService", client =>
{
    client.BaseAddress = new Uri(builder.Configuration["AiService:BaseUrl"] ?? "http://localhost:8000");
    //client.Timeout = TimeSpan.FromMinutes(5);
    client.Timeout = TimeSpan.FromSeconds(timeoutSeconds);
});
// Register .NET 9 native OpenAPI
builder.Services.AddOpenApi();
builder.Services.AddScoped<WorkspacePlannerService>();
builder.Services.AddScoped<GitAuditOrchestrator>();
builder.Services.AddScoped<IJobDispatcher, HangfireSqlJobDispatcher>();
// 2. Database registration
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection"),
        b => b.MigrationsAssembly(typeof(ApplicationDbContext).Assembly.FullName)
    ));
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUserContext, HttpCurrentUserContext>();
builder.Services.AddScoped<IApplicationDbContext>(sp => 
    sp.GetRequiredService<ApplicationDbContext>());

builder.Services.AddScoped<IDocumentService, DocumentService>();
builder.Services.AddScoped<IDocumentExtractor, DocumentExtractor>();
builder.Services.AddScoped<IBlobStorageService, LocalDiskBlobStorageService>();
//builder.Services.AddScoped<IAiServiceClient, HttpAiServiceClient>();
builder.Services.AddScoped<IWorkspaceAiClient, HttpAiServiceClient>();
builder.Services.AddHangfire(config => config
    .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
    .UseSimpleAssemblyNameTypeSerializer()
    .UseRecommendedSerializerSettings()
    .UseSqlServerStorage(builder.Configuration.GetConnectionString("DefaultConnection")));
builder.Services.AddHangfireServer(options =>
{
    options.WorkerCount = 1; // Prevents local Ollama RAM/VRAM exhaustion
});
builder.Services.AddSingleton<StructuredHangfireJobFilter>();
// 3. CORS policy for Angular dev server
const string corsPolicyName = "AllowAngularDev";
builder.Services.AddCors(options =>
{
    options.AddPolicy(corsPolicyName, policy =>
    {
        policy.WithOrigins("http://localhost:4200")
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

builder.Services.AddIdentityCore<ApplicationUser>(options =>
{
    options.Password.RequireDigit = true;
    options.Password.RequiredLength = 8;
    options.Password.RequireUppercase = false;
    options.Password.RequireNonAlphanumeric = false;
    options.User.RequireUniqueEmail = true;
})
.AddRoles<IdentityRole<Guid>>()
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultTokenProviders();
builder.Services.AddScoped<IIdentityService, IdentityService>();

var jwtKey = builder.Configuration["Jwt:SecretKey"] ?? "AIW_Platform_Super_Secret_Key_32_Bytes_Long_Minimum!";
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"] ?? "AIW-Platform",
            ValidateAudience = true,
            ValidAudience = builder.Configuration["Jwt:Audience"] ?? "AIW-Platform-Client",
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30)
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("RequireAdmin", p => p.RequireRole("Admin"));
    options.AddPolicy("RequireMemberOrAdmin", p => p.RequireRole("Member", "Admin"));
});

var app = builder.Build();
GlobalJobFilters.Filters.Add(app.Services.GetRequiredService<StructuredHangfireJobFilter>());

app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        var exception = context.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerFeature>()?.Error;
        if (exception is not null)
        {
            var logger = context.RequestServices
                .GetRequiredService<ILoggerFactory>()
                .CreateLogger("UnhandledException");
            logger.LogError(exception, "Unhandled exception for trace {TraceId}", context.TraceIdentifier);
        }

        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await context.Response.WriteAsJsonAsync(new
        {
            title = "An unexpected error occurred.",
            traceId = context.TraceIdentifier
        });
    });
});
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    // Expose /openapi/v1.json
    app.MapOpenApi();
    // Expose interactive API documentation at /scalar/v1
    app.MapScalarApiReference();
    app.UseHangfireDashboard("/hangfire");
}

app.UseHttpsRedirection();
app.UseCors(corsPolicyName);
app.UseAuthentication();
app.Use(async (context, next) =>
{
    var timer = Stopwatch.StartNew();
    var traceId = Activity.Current?.TraceId.ToString() ?? context.TraceIdentifier;
    var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? context.User.FindFirstValue("sub");
    using (LogContext.PushProperty("TraceId", traceId))
    using (LogContext.PushProperty("RequestPath", context.Request.Path.Value))
    using (LogContext.PushProperty("UserId", userId))
    {
        try
        {
            await next();
        }
        finally
        {
            timer.Stop();
            var logger = context.RequestServices.GetRequiredService<ILoggerFactory>()
                .CreateLogger("HttpRequest");
            logger.LogInformation(
                "HTTP {Method} {Route} responded {StatusCode} in {ElapsedMilliseconds} ms for user {UserId}",
                context.Request.Method,
                context.Request.Path.Value,
                context.Response.StatusCode,
                timer.Elapsed.TotalMilliseconds,
                userId);
        }
    }
});
app.UseAuthorization();
app.MapControllers();

var clientDiagnostics = app.MapPost("/api/diagnostics/client-logs", (
    ClientLogEntry entry,
    ILoggerFactory loggerFactory) =>
{
    if (string.IsNullOrWhiteSpace(entry.Level) ||
        string.IsNullOrWhiteSpace(entry.Source) ||
        string.IsNullOrWhiteSpace(entry.Message) ||
        entry.Message.Length > 16_000 ||
        (entry.Details?.Length ?? 0) > 32_000)
    {
        return Results.BadRequest(new { error = "Invalid client diagnostic entry." });
    }

    var logger = loggerFactory.CreateLogger("ClientDiagnostics");
    var logLevel = entry.Level.ToLowerInvariant() switch
    {
        "fatal" or "critical" => LogLevel.Critical,
        "error" => LogLevel.Error,
        "warning" or "warn" => LogLevel.Warning,
        _ => LogLevel.Information
    };
    logger.Log(
        logLevel,
        "Browser diagnostic from {ClientSource}: {ClientMessage}; URL {ClientUrl}; HTTP status {ClientStatusCode}; details {ClientDetails}; client timestamp {ClientTimestamp}",
        entry.Source,
        entry.Message,
        entry.Url,
        entry.StatusCode,
        entry.Details,
        entry.Timestamp);
    return Results.Accepted();
});
if (app.Environment.IsDevelopment())
{
    clientDiagnostics.AllowAnonymous();
}
else
{
    clientDiagnostics.RequireAuthorization();
}

app.Run();