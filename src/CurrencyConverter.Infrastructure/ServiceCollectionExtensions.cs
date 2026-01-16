using CurrencyConverter.Application.Abstractions;
using CurrencyConverter.Infrastructure.Http;
using CurrencyConverter.Infrastructure.Providers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CurrencyConverter.Infrastructure;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddFrankfurterProvider(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        string? baseUrl = configuration["Frankfurter:BaseUrl"];
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            throw new InvalidOperationException("Frankfurter:BaseUrl configuration is missing.");
        }

        services.AddHttpContextAccessor();
        services.AddTransient<CorrelationIdHandler>();

        services.AddHttpClient<FrankfurterCurrencyProvider>(client =>
            {
                client.BaseAddress = new Uri(baseUrl, UriKind.Absolute);
            })
            .AddHttpMessageHandler<CorrelationIdHandler>();

        services.AddScoped<ICurrencyProvider>(sp => sp.GetRequiredService<FrankfurterCurrencyProvider>());

        return services;
    }
}
