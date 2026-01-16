using CurrencyConverter.Application.Contracts;

namespace CurrencyConverter.Application.Abstractions;

public interface ICurrencyProvider
{
    Task<LatestRatesResponse> GetLatestRatesAsync(
        string baseCurrency,
        CancellationToken cancellationToken = default);

    Task<ConvertResponse> ConvertAsync(
        ConvertRequest request,
        CancellationToken cancellationToken = default);

    Task<HistoricalRatesResponse> GetHistoricalRatesAsync(
        string baseCurrency,
        DateTime startDate,
        DateTime endDate,
        CancellationToken cancellationToken = default);
}
