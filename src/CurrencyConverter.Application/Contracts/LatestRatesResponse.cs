namespace CurrencyConverter.Application.Contracts;

public sealed record LatestRatesResponse
{
    public string BaseCurrency { get; init; } = string.Empty;
    public DateTime Date { get; init; }
    public IReadOnlyDictionary<string, decimal> Rates { get; init; } =
        new Dictionary<string, decimal>(StringComparer.Ordinal);
}
