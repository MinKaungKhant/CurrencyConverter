namespace CurrencyConverter.Application.Options;

public sealed class CachingOptions
{
    public int LatestTtlSeconds { get; init; } = 60;
    public int HistoricalTtlSeconds { get; init; } = 300;
}
