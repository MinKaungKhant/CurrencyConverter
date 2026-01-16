using CurrencyConverter.Application.Abstractions;
using CurrencyConverter.Application.Contracts;
using CurrencyConverter.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CurrencyConverter.Api.Controllers;

[ApiController]
[Route("api/v1/rates")]
public sealed class RatesController : ControllerBase
{
    private readonly IExchangeRateService _exchangeRateService;

    public RatesController(IExchangeRateService exchangeRateService)
    {
        _exchangeRateService = exchangeRateService;
    }

    [HttpGet("latest")]
    [Authorize(Policy = "Rates.Read")]
    public async Task<ActionResult<LatestRatesResponse>> GetLatest(
        [FromQuery(Name = "base")] string baseCurrency,
        CancellationToken cancellationToken)
    {
        LatestRatesResponse response =
            await _exchangeRateService.GetLatestRatesAsync(baseCurrency, cancellationToken);

        return Ok(FilterExcludedLatestRates(response));
    }

    [HttpGet("history")]
    [Authorize(Policy = "Rates.Read")]
    public async Task<ActionResult<HistoricalRatesResponse>> GetHistory(
        [FromQuery(Name = "base")] string baseCurrency,
        [FromQuery] DateTime start,
        [FromQuery] DateTime end,
        [FromQuery] int page,
        [FromQuery] int pageSize,
        CancellationToken cancellationToken)
    {
        HistoricalRatesResponse response = await _exchangeRateService.GetHistoricalRatesAsync(
            baseCurrency,
            start,
            end,
            page,
            pageSize,
            cancellationToken);

        return Ok(FilterExcludedHistoricalRates(response));
    }

    private static LatestRatesResponse FilterExcludedLatestRates(LatestRatesResponse response)
    {
        var filteredRates = response.Rates
            .Where(rate => !IsExcluded(rate.Key))
            .ToDictionary(rate => rate.Key, rate => rate.Value, StringComparer.Ordinal);

        return response with { Rates = filteredRates };
    }

    private static HistoricalRatesResponse FilterExcludedHistoricalRates(HistoricalRatesResponse response)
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

    private static bool IsExcluded(string currencyCode)
    {
        if (string.IsNullOrWhiteSpace(currencyCode))
        {
            return false;
        }

        return CurrencyCodeRules.ExcludedCurrencies.Contains(currencyCode.Trim().ToUpperInvariant());
    }
}
