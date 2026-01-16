using CurrencyConverter.Application.Abstractions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CurrencyConverter.Infrastructure.Providers;

public sealed class CurrencyProviderFactory : ICurrencyProviderFactory
{
    private readonly IServiceProvider _serviceProvider;
    private readonly IConfiguration _configuration;

    public CurrencyProviderFactory(IServiceProvider serviceProvider, IConfiguration configuration)
    {
        _serviceProvider = serviceProvider;
        _configuration = configuration;
    }

    public ICurrencyProvider GetProvider(string? providerName = null)
    {
        string? selected = providerName;
        if (string.IsNullOrWhiteSpace(selected))
        {
            selected = _configuration["ExchangeProviders:Default"];
        }

        if (!string.IsNullOrWhiteSpace(selected) &&
            !selected.Equals("Frankfurter", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"Currency provider '{selected}' is not registered.");
        }

        return _serviceProvider.GetRequiredService<ICurrencyProvider>();
    }
}
