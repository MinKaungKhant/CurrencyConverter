using CurrencyConverter.Application.Abstractions;
using CurrencyConverter.Application.Contracts;
using CurrencyConverter.Application.Exceptions;
using CurrencyConverter.Application.Options;
using CurrencyConverter.Application.Services;
using Microsoft.Extensions.Caching.Memory;
using Xunit;

namespace CurrencyConverter.Tests;

public class ExchangeRateServiceValidationTests
{
    [Theory]
    [InlineData("TRY")]
    [InlineData("PLN")]
    [InlineData("THB")]
    [InlineData("MXN")]
    public async Task GetLatestRatesAsync_ExcludedBase_ThrowsValidationException(string baseCurrency)
    {
        var service = CreateService();

        await Assert.ThrowsAsync<ValidationException>(() =>
            service.GetLatestRatesAsync(baseCurrency));
    }

    [Theory]
    [InlineData("usd")]
    [InlineData("EURO")]
    [InlineData("12")]
    public async Task GetLatestRatesAsync_InvalidBaseFormat_ThrowsValidationException(string baseCurrency)
    {
        var service = CreateService();

        await Assert.ThrowsAsync<ValidationException>(() =>
            service.GetLatestRatesAsync(baseCurrency));
    }

    [Theory]
    [InlineData("TRY", "USD")]
    [InlineData("EUR", "PLN")]
    public async Task ConvertAsync_ExcludedCurrency_ThrowsValidationException(string from, string to)
    {
        var service = CreateService();

        var request = new ConvertRequest
        {
            Amount = 10m,
            From = from,
            To = to
        };

        await Assert.ThrowsAsync<ValidationException>(() =>
            service.ConvertAsync(request));
    }

    [Fact]
    public async Task GetHistoricalRatesAsync_ExcludedBase_ThrowsValidationException()
    {
        var service = CreateService();

        DateTime start = new(2020, 1, 1);
        DateTime end = new(2020, 1, 2);

        await Assert.ThrowsAsync<ValidationException>(() =>
            service.GetHistoricalRatesAsync("MXN", start, end, 1, 10));
    }

    [Fact]
    public async Task GetHistoricalRatesAsync_StartAfterEnd_ThrowsValidationException()
    {
        var service = CreateService();

        DateTime start = new(2020, 1, 5);
        DateTime end = new(2020, 1, 1);

        await Assert.ThrowsAsync<ValidationException>(() =>
            service.GetHistoricalRatesAsync("EUR", start, end, 1, 10));
    }

    [Fact]
    public async Task GetHistoricalRatesAsync_PaginatesAndReturnsMetadata()
    {
        DateTime start = new(2020, 1, 1);
        DateTime end = new(2020, 1, 3);

        var historicalRates = new[]
        {
            new HistoricalRateEntry
            {
                Date = new DateTime(2020, 1, 3),
                Rates = new Dictionary<string, decimal>(StringComparer.Ordinal)
                {
                    ["USD"] = 1.3m
                }
            },
            new HistoricalRateEntry
            {
                Date = new DateTime(2020, 1, 1),
                Rates = new Dictionary<string, decimal>(StringComparer.Ordinal)
                {
                    ["USD"] = 1.1m
                }
            },
            new HistoricalRateEntry
            {
                Date = new DateTime(2020, 1, 2),
                Rates = new Dictionary<string, decimal>(StringComparer.Ordinal)
                {
                    ["USD"] = 1.2m
                }
            }
        };

        var service = CreateService(new StubCurrencyProvider(historicalRates));

        HistoricalRatesResponse result = await service.GetHistoricalRatesAsync(
            "EUR",
            start,
            end,
            page: 2,
            pageSize: 2);

        Assert.NotNull(result.Pagination);
        Assert.Equal(2, result.Pagination!.Page);
        Assert.Equal(2, result.Pagination.PageSize);
        Assert.Equal(3, result.Pagination.TotalItems);
        Assert.Equal(2, result.Pagination.TotalPages);
        Assert.Single(result.Rates);
        Assert.Equal(new DateTime(2020, 1, 3), result.Rates[0].Date);
    }

    private static ExchangeRateService CreateService(ICurrencyProvider? provider = null)
    {
        var factory = new TestCurrencyProviderFactory(provider ?? new StubCurrencyProvider());
        var cache = new MemoryCache(new MemoryCacheOptions());
        var options = new CachingOptions
        {
            LatestTtlSeconds = 60,
            HistoricalTtlSeconds = 60
        };

        return new ExchangeRateService(factory, cache, options);
    }

    private sealed class TestCurrencyProviderFactory : ICurrencyProviderFactory
    {
        private readonly ICurrencyProvider _provider;

        public TestCurrencyProviderFactory(ICurrencyProvider provider)
        {
            _provider = provider;
        }

        public ICurrencyProvider GetProvider(string? providerName = null)
        {
            return _provider;
        }
    }

    private sealed class StubCurrencyProvider : ICurrencyProvider
    {
        private readonly IReadOnlyList<HistoricalRateEntry> _historicalRates;

        public StubCurrencyProvider(IReadOnlyList<HistoricalRateEntry>? historicalRates = null)
        {
            _historicalRates = historicalRates ?? Array.Empty<HistoricalRateEntry>();
        }

        public Task<LatestRatesResponse> GetLatestRatesAsync(
            string baseCurrency,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new LatestRatesResponse
            {
                BaseCurrency = baseCurrency,
                Date = DateTime.UtcNow.Date,
                Rates = new Dictionary<string, decimal>(StringComparer.Ordinal)
            });
        }

        public Task<ConvertResponse> ConvertAsync(
            ConvertRequest request,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new ConvertResponse
            {
                Amount = request.Amount,
                From = request.From,
                To = request.To,
                Rate = 1.0m,
                ConvertedAmount = request.Amount
            });
        }

        public Task<HistoricalRatesResponse> GetHistoricalRatesAsync(
            string baseCurrency,
            DateTime startDate,
            DateTime endDate,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new HistoricalRatesResponse
            {
                BaseCurrency = baseCurrency,
                StartDate = startDate,
                EndDate = endDate,
                Rates = _historicalRates
            });
        }
    }
}
