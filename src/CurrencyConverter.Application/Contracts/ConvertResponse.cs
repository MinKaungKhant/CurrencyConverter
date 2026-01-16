namespace CurrencyConverter.Application.Contracts;

public sealed record ConvertResponse
{
    public decimal Amount { get; init; }
    public string From { get; init; } = string.Empty;
    public string To { get; init; } = string.Empty;
    public decimal Rate { get; init; }
    public decimal ConvertedAmount { get; init; }
}
