namespace CurrencyConverter.Application.Abstractions;

public interface ICurrencyProviderFactory
{
    ICurrencyProvider GetProvider(string? providerName = null);
}
