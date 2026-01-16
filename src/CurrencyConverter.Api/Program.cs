using CurrencyConverter.Application.Abstractions;
using CurrencyConverter.Application.Contracts;
using CurrencyConverter.Application.Exceptions;
using CurrencyConverter.Application.Options;
using CurrencyConverter.Application.Services;
using CurrencyConverter.Domain;
using CurrencyConverter.Infrastructure;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Polly.CircuitBreaker;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddMemoryCache();
builder.Services.AddSingleton(sp =>
    builder.Configuration.GetSection("Caching").Get<CachingOptions>() ?? new CachingOptions());
builder.Services.AddScoped<IExchangeRateService, ExchangeRateService>();

builder.Services.AddFrankfurterProvider(builder.Configuration);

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

var api = app.MapGroup("/api/v1");

api.MapGet("/rates/latest", async (
        [FromQuery(Name = "base")] string baseCurrency,
        IExchangeRateService exchangeRateService,
        CancellationToken cancellationToken) =>
    {
        LatestRatesResponse response =
            await exchangeRateService.GetLatestRatesAsync(baseCurrency, cancellationToken);

        return Results.Ok(FilterExcludedLatestRates(response));
    })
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
