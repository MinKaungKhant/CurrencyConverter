using System.Globalization;
using CurrencyConverter.Application.Abstractions;
using CurrencyConverter.Application.Contracts;
using CurrencyConverter.Application.Options;
using Microsoft.Extensions.Caching.Memory;

namespace CurrencyConverter.Application.Services;

public sealed class ExchangeRateService : IExchangeRateService
{
    private readonly ICurrencyProviderFactory _providerFactory;
    private readonly IMemoryCache _cache;
    private readonly CachingOptions _options;

    public ExchangeRateService(
        ICurrencyProviderFactory providerFactory,
        IMemoryCache cache,
        CachingOptions options)
    {
        _providerFactory = providerFactory;
        _cache = cache;
        _options = options;
    }

    public async Task<LatestRatesResponse> GetLatestRatesAsync(
        string baseCurrency,
        CancellationToken cancellationToken = default)
    {
        int ttlSeconds = _options.LatestTtlSeconds;
        if (ttlSeconds <= 0)
        {
            return await GetProvider().GetLatestRatesAsync(baseCurrency, cancellationToken)
                .ConfigureAwait(false);
        }

        string cacheKey = BuildLatestKey(baseCurrency);
        LatestRatesResponse? cached = await _cache.GetOrCreateAsync(cacheKey, entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(ttlSeconds);
                return GetProvider().GetLatestRatesAsync(baseCurrency, cancellationToken);
            })
            .ConfigureAwait(false);

        return cached ?? throw new InvalidOperationException("Latest rates response was empty.");
    }

    public async Task<ConvertResponse> ConvertAsync(
        ConvertRequest request,
        CancellationToken cancellationToken = default)
    {
        int ttlSeconds = _options.LatestTtlSeconds;
        if (ttlSeconds <= 0)
        {
            return await GetProvider().ConvertAsync(request, cancellationToken)
                .ConfigureAwait(false);
        }

        string cacheKey = BuildConvertKey(request);
        ConvertResponse? cached = await _cache.GetOrCreateAsync(cacheKey, entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(ttlSeconds);
                return GetProvider().ConvertAsync(request, cancellationToken);
            })
            .ConfigureAwait(false);

        return cached ?? throw new InvalidOperationException("Conversion response was empty.");
    }

    public async Task<HistoricalRatesResponse> GetHistoricalRatesAsync(
        string baseCurrency,
        DateTime startDate,
        DateTime endDate,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        HistoricalRatesResponse fullResponse = await GetHistoricalResponseAsync(
                baseCurrency,
                startDate,
                endDate,
                cancellationToken)
            .ConfigureAwait(false);

        var orderedRates = fullResponse.Rates
            .OrderBy(rate => rate.Date)
            .ToList();

        int totalItems = orderedRates.Count;
        int safePageSize = pageSize <= 0 ? totalItems : pageSize;
        int safePage = page <= 0 ? 1 : page;
        int totalPages = safePageSize == 0
            ? 0
            : (int)Math.Ceiling(totalItems / (double)safePageSize);

        IReadOnlyList<HistoricalRateEntry> pagedRates = safePageSize == 0
            ? Array.Empty<HistoricalRateEntry>()
            : orderedRates
                .Skip((safePage - 1) * safePageSize)
                .Take(safePageSize)
                .ToList();

        return new HistoricalRatesResponse
        {
            BaseCurrency = fullResponse.BaseCurrency,
            StartDate = fullResponse.StartDate,
            EndDate = fullResponse.EndDate,
            Rates = pagedRates,
            Pagination = new PaginationMetadata
            {
                Page = safePage,
                PageSize = safePageSize,
                TotalItems = totalItems,
                TotalPages = totalPages
            }
        };
    }

    private async Task<HistoricalRatesResponse> GetHistoricalResponseAsync(
        string baseCurrency,
        DateTime startDate,
        DateTime endDate,
        CancellationToken cancellationToken)
    {
        int ttlSeconds = _options.HistoricalTtlSeconds;
        if (ttlSeconds <= 0)
        {
            return await GetProvider().GetHistoricalRatesAsync(baseCurrency, startDate, endDate, cancellationToken)
                .ConfigureAwait(false);
        }

        string cacheKey = BuildHistoricalKey(baseCurrency, startDate, endDate);
        HistoricalRatesResponse? cached = await _cache.GetOrCreateAsync(cacheKey, entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(ttlSeconds);
                return GetProvider().GetHistoricalRatesAsync(baseCurrency, startDate, endDate, cancellationToken);
            })
            .ConfigureAwait(false);

        return cached ?? throw new InvalidOperationException("Historical rates response was empty.");
    }

    private ICurrencyProvider GetProvider()
    {
        return _providerFactory.GetProvider();
    }

    private static string BuildLatestKey(string baseCurrency)
    {
        return $"latest:{NormalizeCurrency(baseCurrency)}";
    }

    private static string BuildConvertKey(ConvertRequest request)
    {
        string amount = request.Amount.ToString(CultureInfo.InvariantCulture);
        return $"convert:{NormalizeCurrency(request.From)}:{NormalizeCurrency(request.To)}:{amount}";
    }

    private static string BuildHistoricalKey(string baseCurrency, DateTime startDate, DateTime endDate)
    {
        string start = startDate.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        string end = endDate.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        return $"history:{NormalizeCurrency(baseCurrency)}:{start}:{end}";
    }

    private static string NormalizeCurrency(string currencyCode)
    {
        return currencyCode.Trim().ToUpperInvariant();
    }
}
