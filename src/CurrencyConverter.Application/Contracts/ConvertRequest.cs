namespace CurrencyConverter.Application.Contracts;

public sealed record ConvertRequest
{
    public decimal Amount { get; init; }
    public string From { get; init; } = string.Empty;
    public string To { get; init; } = string.Empty;
}
