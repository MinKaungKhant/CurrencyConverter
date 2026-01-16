using CurrencyConverter.Api.Middleware;
using CurrencyConverter.Application.Abstractions;
using CurrencyConverter.Application.Contracts;
using CurrencyConverter.Application.Exceptions;
using CurrencyConverter.Application.Options;
using CurrencyConverter.Application.Services;
using CurrencyConverter.Domain;
using CurrencyConverter.Infrastructure;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;
using Polly.CircuitBreaker;
using System.Text;
using Serilog;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Host.UseSerilog((context, services, config) =>
    config.ReadFrom.Configuration(context.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext()
        .WriteTo.Console());

builder.Services.AddOpenTelemetry()
    .WithTracing(tracerProviderBuilder =>
        tracerProviderBuilder
            .SetResourceBuilder(ResourceBuilder.CreateDefault().AddService("CurrencyConverter.Api"))
            .AddAspNetCoreInstrumentation()
            .AddHttpClientInstrumentation()
            .AddConsoleExporter());

builder.Services.AddMemoryCache();
builder.Services.AddSingleton(sp =>
    builder.Configuration.GetSection("Caching").Get<CachingOptions>() ?? new CachingOptions());
builder.Services.AddScoped<IExchangeRateService, ExchangeRateService>();

builder.Services.AddFrankfurterProvider(builder.Configuration);

string jwtIssuer = builder.Configuration["Jwt:Issuer"]
    ?? throw new InvalidOperationException("Jwt:Issuer configuration is missing.");
string jwtAudience = builder.Configuration["Jwt:Audience"]
    ?? throw new InvalidOperationException("Jwt:Audience configuration is missing.");
string jwtKey = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException("Jwt:Key configuration is missing.");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtIssuer,
            ValidAudience = jwtAudience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            RoleClaimType = "role"
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("Rates.Read", policy =>
        policy.RequireAuthenticatedUser()
            .RequireClaim("clientId")
            .RequireClaim("role", "Rates.Read"));

    options.AddPolicy("Convert.Execute", policy =>
        policy.RequireAuthenticatedUser()
            .RequireClaim("clientId")
            .RequireClaim("role", "Convert.Execute"));
});

int permitLimit = builder.Configuration.GetValue<int?>("RateLimiting:PermitLimit") ?? 60;
int windowSeconds = builder.Configuration.GetValue<int?>("RateLimiting:WindowSeconds") ?? 60;
int queueLimit = builder.Configuration.GetValue<int?>("RateLimiting:QueueLimit") ?? 0;

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("PerIp", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permitLimit,
                Window = TimeSpan.FromSeconds(windowSeconds),
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                QueueLimit = queueLimit
            }));
});

var app = builder.Build();

app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        var exception = context.Features.Get<IExceptionHandlerFeature>()?.Error;
        if (exception is null)
        {
            return;
        }

        int statusCode = StatusCodes.Status500InternalServerError;
        string title = "Unexpected error";
        string detail = "An unexpected error occurred.";

        if (exception is ValidationException validationException)
        {
            statusCode = StatusCodes.Status400BadRequest;
            title = "Validation failed";
            detail = validationException.Message;
        }
        else if (exception is BrokenCircuitException ||
                 exception is HttpRequestException ||
                 exception is TaskCanceledException)
        {
            statusCode = StatusCodes.Status503ServiceUnavailable;
            title = "Service unavailable";
            detail = "Upstream service is unavailable.";
        }

        var problemDetails = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = detail,
            Instance = context.Request.Path
        };

        if (exception is ValidationException withErrors && withErrors.Errors.Count > 0)
        {
            problemDetails.Extensions["errors"] = withErrors.Errors;
        }

        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/problem+json";
        await context.Response.WriteAsJsonAsync(problemDetails);
    });
});

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseMiddleware<RequestLoggingMiddleware>();

app.UseRateLimiter();

app.UseAuthentication();

app.Use(async (context, next) =>
{
    if (context.User.Identity?.IsAuthenticated == true)
    {
        string? clientId = context.User.FindFirst("clientId")?.Value;
        if (!string.IsNullOrWhiteSpace(clientId))
        {
            context.Items["ClientId"] = clientId;
        }
    }

    await next().ConfigureAwait(false);
});

app.UseAuthorization();

var api = app.MapGroup("/api/v1");
api.RequireRateLimiting("PerIp");

api.MapGet("/rates/latest", async (
        [FromQuery(Name = "base")] string baseCurrency,
        IExchangeRateService exchangeRateService,
        CancellationToken cancellationToken) =>
    {
        LatestRatesResponse response =
            await exchangeRateService.GetLatestRatesAsync(baseCurrency, cancellationToken);

        return Results.Ok(FilterExcludedLatestRates(response));
    })
    .RequireAuthorization("Rates.Read")
    .WithOpenApi();

api.MapPost("/convert", async (
        ConvertRequest request,
        IExchangeRateService exchangeRateService,
        CancellationToken cancellationToken) =>
    {
        ConvertResponse response =
            await exchangeRateService.ConvertAsync(request, cancellationToken);

        return Results.Ok(response);
    })
    .RequireAuthorization("Convert.Execute")
    .WithOpenApi();

api.MapGet("/rates/history", async (
        [FromQuery(Name = "base")] string baseCurrency,
        [FromQuery] DateTime start,
        [FromQuery] DateTime end,
        [FromQuery] int page,
        [FromQuery] int pageSize,
        IExchangeRateService exchangeRateService,
        CancellationToken cancellationToken) =>
    {
        HistoricalRatesResponse response = await exchangeRateService.GetHistoricalRatesAsync(
            baseCurrency,
            start,
            end,
            page,
            pageSize,
            cancellationToken);

        return Results.Ok(FilterExcludedHistoricalRates(response));
    })
    .RequireAuthorization("Rates.Read")
    .WithOpenApi();

app.Run();

static LatestRatesResponse FilterExcludedLatestRates(LatestRatesResponse response)
{
    var filteredRates = response.Rates
        .Where(rate => !IsExcluded(rate.Key))
        .ToDictionary(rate => rate.Key, rate => rate.Value, StringComparer.Ordinal);

    return response with { Rates = filteredRates };
}

static HistoricalRatesResponse FilterExcludedHistoricalRates(HistoricalRatesResponse response)
{
    var filteredRates = response.Rates
        .Select(entry =>
        {
            var filteredEntryRates = entry.Rates
                .Where(rate => !IsExcluded(rate.Key))
                .ToDictionary(rate => rate.Key, rate => rate.Value, StringComparer.Ordinal);

            return entry with { Rates = filteredEntryRates };
        })
        .ToList();

    return response with { Rates = filteredRates };
}

static bool IsExcluded(string currencyCode)
{
    if (string.IsNullOrWhiteSpace(currencyCode))
    {
        return false;
    }

    return CurrencyCodeRules.ExcludedCurrencies.Contains(currencyCode.Trim().ToUpperInvariant());
}
