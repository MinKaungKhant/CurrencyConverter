using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace CurrencyConverter.Infrastructure.Http;

public sealed class CorrelationIdHandler : DelegatingHandler
{
    public const string HeaderName = "Correlation-Id";

    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ILogger<CorrelationIdHandler> _logger;

    public CorrelationIdHandler(
        IHttpContextAccessor httpContextAccessor,
        ILogger<CorrelationIdHandler> logger)
    {
        _httpContextAccessor = httpContextAccessor;
        _logger = logger;
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        string correlationId = GetOrCreateCorrelationId();

        if (request.Headers.Contains(HeaderName))
        {
            request.Headers.Remove(HeaderName);
        }

        request.Headers.Add(HeaderName, correlationId);
        Activity.Current?.SetTag("correlation.id", correlationId);

        _logger.LogInformation(
            "Frankfurter request {Method} {Url} with CorrelationId {CorrelationId}",
            request.Method,
            request.RequestUri,
            correlationId);

        return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
    }

    private string GetOrCreateCorrelationId()
    {
        var context = _httpContextAccessor.HttpContext;
        if (context?.Request?.Headers.TryGetValue(HeaderName, out var headerValue) == true)
        {
            string value = headerValue.ToString();
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value;
            }
        }

        return Guid.NewGuid().ToString("N");
    }
}
