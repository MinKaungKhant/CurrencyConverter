using System.Net;
using System.Net.Http.Headers;
using CurrencyConverter.Api;
using CurrencyConverter.Application.Abstractions;
using CurrencyConverter.Application.Contracts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace CurrencyConverter.Tests;

public class ApiIntegrationTests : IClassFixture<TestApiFactory>
{
    private readonly TestApiFactory _factory;

    public ApiIntegrationTests(TestApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task GetLatestRates_ReturnsOk_WhenAuthorized()
    {
        using HttpClient client = CreateClientWithToken("Rates.Read");

        HttpResponseMessage response = await client.GetAsync("/api/v1/rates/latest?base=EUR");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task GetLatestRates_ReturnsUnauthorized_WhenMissingToken()
    {
        using HttpClient client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });

        HttpResponseMessage response = await client.GetAsync("/api/v1/rates/latest?base=EUR");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task GetLatestRates_ReturnsForbidden_WhenRoleMissing()
    {
        using HttpClient client = CreateClientWithToken("Convert.Execute");

        HttpResponseMessage response = await client.GetAsync("/api/v1/rates/latest?base=EUR");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private HttpClient CreateClientWithToken(string role)
    {
        HttpClient client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });

        string token = JwtTokenHelper.CreateToken(
            TestApiFactory.JwtIssuer,
            TestApiFactory.JwtAudience,
            TestApiFactory.JwtKey,
            "test-client",
            new[] { role });

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }
}

public sealed class TestApiFactory : WebApplicationFactory<Program>
{
    public const string JwtIssuer = "CurrencyConverter";
    public const string JwtAudience = "CurrencyConverterClients";
    public const string JwtKey = "ReplaceWithASecureKeyAtLeast32Chars";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((context, config) =>
        {
            var settings = new Dictionary<string, string?>
            {
                ["Jwt:Issuer"] = JwtIssuer,
                ["Jwt:Audience"] = JwtAudience,
                ["Jwt:Key"] = JwtKey,
                ["Frankfurter:BaseUrl"] = "https://api.frankfurter.app/",
                ["ExchangeProviders:Default"] = "Frankfurter"
            };

            config.AddInMemoryCollection(settings);
        });

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IExchangeRateService>();
            services.AddScoped<IExchangeRateService, StubExchangeRateService>();
        });
    }
}

internal sealed class StubExchangeRateService : IExchangeRateService
{
    public Task<LatestRatesResponse> GetLatestRatesAsync(
        string baseCurrency,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(new LatestRatesResponse
        {
            BaseCurrency = baseCurrency,
            Date = DateTime.UtcNow.Date,
            Rates = new Dictionary<string, decimal>(StringComparer.Ordinal)
            {
                ["USD"] = 1.1m
            }
        });
    }

    public Task<ConvertResponse> ConvertAsync(
        ConvertRequest request,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(new ConvertResponse
        {
            Amount = request.Amount,
            From = request.From,
            To = request.To,
            Rate = 1.1m,
            ConvertedAmount = request.Amount * 1.1m
        });
    }

    public Task<HistoricalRatesResponse> GetHistoricalRatesAsync(
        string baseCurrency,
        DateTime startDate,
        DateTime endDate,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(new HistoricalRatesResponse
        {
            BaseCurrency = baseCurrency,
            StartDate = startDate,
            EndDate = endDate,
            Rates = Array.Empty<HistoricalRateEntry>(),
            Pagination = new PaginationMetadata
            {
                Page = page <= 0 ? 1 : page,
                PageSize = pageSize <= 0 ? 0 : pageSize,
                TotalItems = 0,
                TotalPages = 0
            }
        });
    }
}
