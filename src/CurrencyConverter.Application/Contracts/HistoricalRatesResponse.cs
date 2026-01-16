namespace CurrencyConverter.Application.Contracts;

public sealed record HistoricalRatesResponse
{
    public string BaseCurrency { get; init; } = string.Empty;
    public DateTime StartDate { get; init; }
    public DateTime EndDate { get; init; }
    public IReadOnlyList<HistoricalRateEntry> Rates { get; init; } =
        Array.Empty<HistoricalRateEntry>();
    public PaginationMetadata? Pagination { get; init; }
}

public sealed record HistoricalRateEntry
{
    public DateTime Date { get; init; }
    public IReadOnlyDictionary<string, decimal> Rates { get; init; } =
        new Dictionary<string, decimal>(StringComparer.Ordinal);
}
