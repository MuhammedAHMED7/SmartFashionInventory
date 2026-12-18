using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration.Json;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql;
using SmartFashionInventory.Api.Infrastructure;
using SmartFashionInventory.Api.Assistant;
using SmartFashionInventory.Api.Identity;
using SmartFashionInventory.Api.Inventory;
using SmartFashionInventory.Api.Operations;
using SmartFashionInventory.Api.Purchasing;
using SmartFashionInventory.Api.Sales;
using SmartFashionInventory.Api.Transfers;
using SmartFashionInventory.Core.Domain;
using SmartFashionInventory.Contracts;

namespace SmartFashionInventory.Api;

public static class ApiHost
{
    public static WebApplication Build(string[] args, TimeProvider? timeProvider = null, ILoggerProvider? logProvider = null) =>
        Build(args, timeProvider, logProvider, null);

    internal static WebApplication Build(string[] args, TimeProvider? timeProvider, ILoggerProvider? logProvider,
        Action<WebApplicationBuilder>? configure)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = args,
            ApplicationName = typeof(ApiHost).Assembly.GetName().Name
        });
        if (logProvider is not null)
            builder.Logging.AddProvider(logProvider);

        builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);
        builder.Logging.AddFilter("Microsoft.AspNetCore.Diagnostics.ExceptionHandlerMiddleware", LogLevel.None);
        builder.Logging.AddFilter("Microsoft.EntityFrameworkCore.Database", LogLevel.None);
        builder.Logging.AddFilter("Npgsql", LogLevel.None);
        builder.Services.AddWindowsService(options => options.ServiceName = "SmartFashionInventory.Api");
        builder.Services.AddProblemDetails();
        builder.Services.AddExceptionHandler<ApiExceptionHandler>();
        builder.Services.AddOpenApi();
        builder.Services.AddAuthentication(StaffAuthenticationHandler.SchemeName)
            .AddScheme<AuthenticationSchemeOptions, StaffAuthenticationHandler>(StaffAuthenticationHandler.SchemeName, _ => { });
        builder.Services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
        builder.Services.AddSingleton<UnknownStaffPassword>();
        builder.Services.AddSingleton(timeProvider ?? TimeProvider.System);
        builder.Services.AddScoped<StaffIdentity>();
        builder.Services.AddScoped<CatalogService>();
        builder.Services.AddScoped<StockRequestService>();
        builder.Services.AddScoped<PurchasingService>();
        builder.Services.AddScoped<SalesService>();
        builder.Services.AddScoped<NoticeFactory>();
        builder.Services.AddScoped<NoticeService>();
        builder.Services.AddScoped<ReportService>();
        builder.Services.AddSingleton<AssistantRegistry>();
        builder.Services.AddSingleton<GeminiBudget>();
        builder.Services.AddScoped<SizeGuideCatalog>();
        builder.Services.AddScoped<SizeGuideService>();
        builder.Services.AddScoped<RetailAssistant>();
        builder.Services.AddSingleton<RetailSelectionCache>();
        builder.Services.AddSingleton<RetailReadBudget>();
        builder.Services.AddOptions<GeminiOptions>().BindConfiguration("Gemini");
        builder.Services.AddHttpClient(GeminiClient.ClientName, http =>
        {
            http.BaseAddress = new Uri("https://generativelanguage.googleapis.com/");
            http.Timeout = Timeout.InfiniteTimeSpan;
        }).ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false })
            .RemoveAllLoggers();
        builder.Services.AddScoped<IGeminiClient>(service => new GeminiClient(
            service.GetRequiredService<IHttpClientFactory>().CreateClient(GeminiClient.ClientName),
            service.GetRequiredService<Microsoft.Extensions.Options.IOptionsMonitor<GeminiOptions>>()));
        builder.Services.AddSingleton<NoticeConnections>();
        builder.Services.AddHostedService<NoticeWorker>();
        builder.Services.AddSignalR();
        builder.Services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            AddStaffLimit(options, "staff-options", 60);
            AddStaffLimit(options, "staff-login", 20);
            AddStaffLimit(options, "staff-registration", 20);
            AddStaffLimit(options, "store-setup", 8);
            AddStaffLimit(options, "staff-refresh", 60);
            AddStaffLimit(options, "staff-sensitive", 10);
            AddStaffLimit(options, "assistant-read", 90);
            AddStaffLimit(options, "assistant-report", 90);
        });
        builder.Services.AddAuthorizationBuilder().SetFallbackPolicy(
            new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        configure?.Invoke(builder);

        var configuredValue = GetDatabaseConfiguration(builder, out var usedLocalUserSecrets);
        var hasDatabase = InventoryDatabaseOptions.TryValidate(configuredValue,
            localOnly: builder.Configuration.GetValue<bool>("AcademicLocalOnly"), out var connectionString, out _);
        builder.Services.AddDbContext<InventoryDbContext>(options =>
            InventoryDatabaseOptions.Configure(options, connectionString));
        builder.Services.AddSingleton(new DatabaseConfiguration(hasDatabase));
        builder.Services.AddHealthChecks().AddCheck<PostgresReadiness>(
            "postgres", tags: ["ready"], timeout: TimeSpan.FromSeconds(3));

        var app = builder.Build();
        app.UseExceptionHandler();
        app.Use(async (context, next) =>
        {
            if (context.Request.IsHttps)
            {
                if (context.Request.Path.StartsWithSegments("/api"))
                {
                    context.Response.Headers.CacheControl = "no-store";
                    if (context.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>()
                        is { IsReadOnly: false } limit)
                    {
                        var metadata = context.GetEndpoint()?.Metadata;
                        limit.MaxRequestBodySize = metadata?.GetMetadata<SizeGuideBody>() is not null ? 4096 :
                            metadata?.GetMetadata<ProductImageUpload>() is not null ? 1_400_000 : 32_768;
                    }
                }

                await next(context);
                return;
            }

            await Results.Problem(statusCode: StatusCodes.Status400BadRequest,
                title: "HTTPS kullanılması zorunludur.").ExecuteAsync(context);
        });
        app.UseRateLimiter();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapStaffIdentity();
        app.MapStoreSetup();
        app.MapCatalogInventory();
        app.MapStockRequests();
        app.MapPurchasing();
        app.MapSales();
        app.MapNotices();
        app.MapReports();
        app.MapAssistant();

        app.MapGet(ServiceHealth.LivePath, (HttpContext context) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            return TypedResults.Ok(new ServiceHealth(ServiceHealth.Healthy));
        }).AllowAnonymous();
        app.MapGet(ServiceHealth.ReadyPath, CheckReadinessAsync)
            .Produces<ServiceHealth>(StatusCodes.Status200OK)
            .Produces<ServiceHealth>(StatusCodes.Status503ServiceUnavailable)
            .AllowAnonymous();
        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi().AllowAnonymous();
        }

        app.MapFallback("{**path}", () => Results.Problem(statusCode: StatusCodes.Status404NotFound,
            title: "İstenen kaynak bulunamadı.")).AllowAnonymous();
        app.Logger.LogInformation("SmartFashionInventory API starting. Database configuration accepted: {Configured}", hasDatabase);
        if (usedLocalUserSecrets)
        {
            app.Logger.LogInformation("Loaded the development database setting from the local User Secrets reference.");
        }

        if (!hasDatabase && app.Environment.IsDevelopment())
        {
            var key = $"ConnectionStrings:{InventoryDatabaseOptions.ConnectionName}";
            var sources = ((IConfigurationRoot)app.Configuration).Providers
                .Where(provider => provider.TryGet(key, out _))
                .Select(provider => provider is FileConfigurationProvider file
                    ? Path.GetFileName(file.Source.Path)
                    : provider.GetType().Name);
            app.Logger.LogWarning("Database configuration sources (in precedence order): {Sources}", string.Join(", ", sources));
        }

        return app;
    }

    private static void AddStaffLimit(RateLimiterOptions options, string name, int requests) =>
        options.AddPolicy(name, context => RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown-address",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = requests, Window = TimeSpan.FromMinutes(1), QueueLimit = 0
            }));

    private static string? GetDatabaseConfiguration(WebApplicationBuilder builder, out bool usedLocalUserSecrets)
    {
        usedLocalUserSecrets = false;
        var value = builder.Configuration.GetConnectionString(InventoryDatabaseOptions.ConnectionName);
        if (!builder.Environment.IsDevelopment() || !string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        var key = $"ConnectionStrings:{InventoryDatabaseOptions.ConnectionName}";
        var provider = ((IConfigurationRoot)builder.Configuration).Providers.LastOrDefault(source => source.TryGet(key, out _));
        if (provider is not null && (provider is not JsonConfigurationProvider json ||
            !string.Equals(Path.GetFileName(json.Source.Path), "appsettings.json", StringComparison.OrdinalIgnoreCase)))
        {
            return value;
        }

        // A development host can reference its User Secrets store when its default profile store
        // is unavailable. The ignored reference file contains a file path, not a credential.
        using var local = new ConfigurationManager();
        local.SetBasePath(builder.Environment.ContentRootPath);
        local.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: false);
        var path = local["Development:UserSecretsFile"];
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path))
        {
            return value;
        }

        using var secrets = new ConfigurationManager();
        secrets.AddJsonFile(path, optional: true, reloadOnChange: false);
        var fallback = secrets.GetConnectionString(InventoryDatabaseOptions.ConnectionName);
        usedLocalUserSecrets = !string.IsNullOrWhiteSpace(fallback);
        return usedLocalUserSecrets ? fallback : value;
    }

    private static async Task<IResult> CheckReadinessAsync(
        HttpContext context, HealthCheckService healthChecks, CancellationToken cancellationToken)
    {
        context.Response.Headers.CacheControl = "no-store";
        var report = await healthChecks.CheckHealthAsync(check => check.Tags.Contains("ready"), cancellationToken);
        return report.Status == HealthStatus.Healthy
            ? TypedResults.Ok(new ServiceHealth(ServiceHealth.Healthy))
            : TypedResults.Json(new ServiceHealth(ServiceHealth.Unavailable),
                statusCode: StatusCodes.Status503ServiceUnavailable);
    }
}

internal sealed class ApiExceptionHandler(
    IProblemDetailsService problemDetailsService, ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is StaffFailure failure)
        {
            context.Response.StatusCode = failure.Status;
            await context.Response.WriteAsJsonAsync(new IdentityProblem(failure.Code, failure.Message), cancellationToken);
            return true;
        }

        if (exception is BadHttpRequestException badRequest)
        {
            context.Response.StatusCode = badRequest.StatusCode;
            await context.Response.WriteAsJsonAsync(new IdentityProblem("invalid_request", "İstek biçimi geçersiz."), cancellationToken);
            return true;
        }

        if (exception is NpgsqlException { IsTransient: true } or
            InvalidOperationException { InnerException: NpgsqlException { IsTransient: true } })
        {
            logger.LogWarning("PostgreSQL is temporarily unavailable. Trace ID: {TraceId}", context.TraceIdentifier);
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            await context.Response.WriteAsJsonAsync(new IdentityProblem("database_unavailable",
                "Veritabanına geçici olarak ulaşılamıyor. Bağlantı sağlandığında yeniden deneyin."), cancellationToken);
            return true;
        }

        logger.LogError("Request failed. Trace ID: {TraceId}", context.TraceIdentifier);
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        var written = await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status500InternalServerError,
                Title = "Sunucuda beklenmeyen bir hata oluştu.",
                Extensions = { ["traceId"] = context.TraceIdentifier }
            }
        });
        if (!written)
        {
            await context.Response.WriteAsync("Sunucuda beklenmeyen bir hata oluştu.", cancellationToken);
        }

        return true;
    }
}

internal sealed record DatabaseConfiguration(bool IsConfigured);
