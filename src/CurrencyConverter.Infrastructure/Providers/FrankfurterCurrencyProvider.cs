using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using CurrencyConverter.Application.Abstractions;
using CurrencyConverter.Application.Contracts;
using Microsoft.Extensions.Logging;

namespace CurrencyConverter.Infrastructure.Providers;

public sealed class FrankfurterCurrencyProvider : ICurrencyProvider
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _httpClient;
    private readonly ILogger<FrankfurterCurrencyProvider> _logger;

    public FrankfurterCurrencyProvider(
        HttpClient httpClient,
        ILogger<FrankfurterCurrencyProvider> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<LatestRatesResponse> GetLatestRatesAsync(
        string baseCurrency,
        CancellationToken cancellationToken = default)
    {
        string url = $"latest?from={Uri.EscapeDataString(baseCurrency)}";
        using HttpResponseMessage response = await _httpClient.GetAsync(url, cancellationToken)
            .ConfigureAwait(false);

        var payload = await ReadResponseAsync<FrankfurterLatestResponse>(response, cancellationToken)
            .ConfigureAwait(false);

        return new LatestRatesResponse
        {
            BaseCurrency = payload.Base,
            Date = payload.Date,
            Rates = payload.Rates
        };
    }

    public async Task<ConvertResponse> ConvertAsync(
        ConvertRequest request,
        CancellationToken cancellationToken = default)
    {
        string amount = request.Amount.ToString(CultureInfo.InvariantCulture);
        string url =
            $"latest?amount={Uri.EscapeDataString(amount)}&from={Uri.EscapeDataString(request.From)}&to={Uri.EscapeDataString(request.To)}";

        using HttpResponseMessage response = await _httpClient.GetAsync(url, cancellationToken)
            .ConfigureAwait(false);

        var payload = await ReadResponseAsync<FrankfurterLatestResponse>(response, cancellationToken)
            .ConfigureAwait(false);

        if (!payload.Rates.TryGetValue(request.To, out decimal convertedAmount))
        {
            throw new InvalidOperationException("Conversion rate not found in response.");
        }

        decimal rate = request.Amount == 0m ? 0m : convertedAmount / request.Amount;

        return new ConvertResponse
        {
            Amount = request.Amount,
            From = request.From,
            To = request.To,
            Rate = rate,
            ConvertedAmount = convertedAmount
        };
    }

    public async Task<HistoricalRatesResponse> GetHistoricalRatesAsync(
        string baseCurrency,
        DateTime startDate,
        DateTime endDate,
        CancellationToken cancellationToken = default)
    {
        string start = startDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string end = endDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string url = $"{start}..{end}?from={Uri.EscapeDataString(baseCurrency)}";

        using HttpResponseMessage response = await _httpClient.GetAsync(url, cancellationToken)
            .ConfigureAwait(false);

        var payload = await ReadResponseAsync<FrankfurterHistoricalResponse>(response, cancellationToken)
            .ConfigureAwait(false);

        var entries = payload.Rates
            .Select(rate => new HistoricalRateEntry
            {
                Date = DateTime.Parse(rate.Key, CultureInfo.InvariantCulture),
                Rates = rate.Value
            })
            .OrderBy(entry => entry.Date)
            .ToList();

        return new HistoricalRatesResponse
        {
            BaseCurrency = payload.Base,
            StartDate = payload.StartDate,
            EndDate = payload.EndDate,
            Rates = entries
        };
    }

    private async Task<T> ReadResponseAsync<T>(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning(
                "Frankfurter request failed with status {StatusCode}",
                response.StatusCode);
        }

        response.EnsureSuccessStatusCode();

        var payload = await response.Content.ReadFromJsonAsync<T>(JsonOptions, cancellationToken)
            .ConfigureAwait(false);

        return payload ?? throw new InvalidOperationException("Frankfurter response was empty.");
    }

    private sealed record FrankfurterLatestResponse
    {
        [JsonPropertyName("amount")]
        public decimal Amount { get; init; }

        [JsonPropertyName("base")]
        public string Base { get; init; } = string.Empty;

        [JsonPropertyName("date")]
        public DateTime Date { get; init; }

        [JsonPropertyName("rates")]
        public Dictionary<string, decimal> Rates { get; init; } =
            new(StringComparer.Ordinal);
    }

    private sealed record FrankfurterHistoricalResponse
    {
        [JsonPropertyName("amount")]
        public decimal Amount { get; init; }

        [JsonPropertyName("base")]
        public string Base { get; init; } = string.Empty;

        [JsonPropertyName("start_date")]
        public DateTime StartDate { get; init; }

        [JsonPropertyName("end_date")]
        public DateTime EndDate { get; init; }

        [JsonPropertyName("rates")]
        public Dictionary<string, Dictionary<string, decimal>> Rates { get; init; } =
            new(StringComparer.Ordinal);
    }
}
