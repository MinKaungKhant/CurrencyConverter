using CurrencyConverter.Application.Contracts;

namespace CurrencyConverter.Application.Abstractions;

public interface IExchangeRateService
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
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
}
