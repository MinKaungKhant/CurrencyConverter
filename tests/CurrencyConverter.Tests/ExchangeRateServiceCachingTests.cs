using CurrencyConverter.Application.Abstractions;
using CurrencyConverter.Application.Contracts;
using CurrencyConverter.Application.Options;
using CurrencyConverter.Application.Services;
using Microsoft.Extensions.Caching.Memory;
using Xunit;

namespace CurrencyConverter.Tests;

public class ExchangeRateServiceCachingTests
{
    [Fact]
    public async Task GetLatestRatesAsync_UsesCacheToReduceProviderCalls()
    {
        var provider = new CountingCurrencyProvider();
        var service = CreateService(provider);

        await service.GetLatestRatesAsync("EUR");
        await service.GetLatestRatesAsync("EUR");

        Assert.Equal(1, provider.LatestCalls);
    }

    [Fact]
    public async Task GetHistoricalRatesAsync_UsesCacheToReduceProviderCalls()
    {
        var provider = new CountingCurrencyProvider();
        var service = CreateService(provider);

        DateTime start = new(2020, 1, 1);
        DateTime end = new(2020, 1, 3);

        await service.GetHistoricalRatesAsync("EUR", start, end, 1, 10);
        await service.GetHistoricalRatesAsync("EUR", start, end, 2, 10);

        Assert.Equal(1, provider.HistoricalCalls);
    }

    [Fact]
    public async Task ConvertAsync_UsesCacheToReduceProviderCalls()
    {
        var provider = new CountingCurrencyProvider();
        var service = CreateService(provider);

        var request = new ConvertRequest
        {
            Amount = 10m,
            From = "EUR",
            To = "USD"
        };

        await service.ConvertAsync(request);
        await service.ConvertAsync(request);

        Assert.Equal(1, provider.ConvertCalls);
    }

    private static ExchangeRateService CreateService(CountingCurrencyProvider provider)
    {
        var factory = new TestCurrencyProviderFactory(provider);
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

    private sealed class CountingCurrencyProvider : ICurrencyProvider
    {
        public int LatestCalls { get; private set; }
        public int HistoricalCalls { get; private set; }
        public int ConvertCalls { get; private set; }

        public Task<LatestRatesResponse> GetLatestRatesAsync(
            string baseCurrency,
            CancellationToken cancellationToken = default)
        {
            LatestCalls++;
            return Task.FromResult(new LatestRatesResponse
            {
                BaseCurrency = baseCurrency,
                Date = DateTime.UtcNow.Date,
                Rates = new Dictionary<string, decimal>(StringComparer.Ordinal)
                {
                    ["USD"] = 1.1m
                }
            });
        }

        public Task<ConvertResponse> ConvertAsync(
            ConvertRequest request,
            CancellationToken cancellationToken = default)
        {
            ConvertCalls++;
            return Task.FromResult(new ConvertResponse
            {
                Amount = request.Amount,
                From = request.From,
                To = request.To,
                Rate = 1.1m,
                ConvertedAmount = request.Amount * 1.1m
            });
        }

        public Task<HistoricalRatesResponse> GetHistoricalRatesAsync(
            string baseCurrency,
            DateTime startDate,
            DateTime endDate,
            CancellationToken cancellationToken = default)
        {
            HistoricalCalls++;
            return Task.FromResult(new HistoricalRatesResponse
            {
                BaseCurrency = baseCurrency,
                StartDate = startDate,
                EndDate = endDate,
                Rates = new[]
                {
                    new HistoricalRateEntry
                    {
                        Date = startDate,
                        Rates = new Dictionary<string, decimal>(StringComparer.Ordinal)
                        {
                            ["USD"] = 1.0m
                        }
                    },
                    new HistoricalRateEntry
                    {
                        Date = startDate.AddDays(1),
                        Rates = new Dictionary<string, decimal>(StringComparer.Ordinal)
                        {
                            ["USD"] = 1.1m
                        }
                    }
                }
            });
        }
    }
}
