using CurrencyConverter.Application.Abstractions;
using CurrencyConverter.Infrastructure.Http;
using CurrencyConverter.Infrastructure.Providers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Polly;
using Polly.Extensions.Http;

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
            .AddPolicyHandler(GetRetryPolicy())
            .AddPolicyHandler(GetCircuitBreakerPolicy())
            .AddHttpMessageHandler<CorrelationIdHandler>();

        services.AddScoped<ICurrencyProvider>(sp => sp.GetRequiredService<FrankfurterCurrencyProvider>());
        services.AddScoped<ICurrencyProviderFactory, CurrencyProviderFactory>();

        return services;
    }

    private static IAsyncPolicy<HttpResponseMessage> GetRetryPolicy()
    {
        return HttpPolicyExtensions
            .HandleTransientHttpError()
            .WaitAndRetryAsync(3, retryAttempt =>
                TimeSpan.FromSeconds(Math.Pow(2, retryAttempt)));
    }

    private static IAsyncPolicy<HttpResponseMessage> GetCircuitBreakerPolicy()
    {
        return HttpPolicyExtensions
            .HandleTransientHttpError()
            .CircuitBreakerAsync(5, TimeSpan.FromSeconds(30));
    }
}
