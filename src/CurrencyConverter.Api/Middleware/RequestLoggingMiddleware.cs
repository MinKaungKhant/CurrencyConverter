using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace CurrencyConverter.Api.Middleware;

public sealed class RequestLoggingMiddleware
{
    private const string CorrelationHeaderName = "Correlation-Id";

    private readonly RequestDelegate _next;
    private readonly ILogger<RequestLoggingMiddleware> _logger;

    public RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        long startTimestamp = Stopwatch.GetTimestamp();
        string correlationId = GetCorrelationId(context);
        string traceId = Activity.Current?.TraceId.ToString() ?? context.TraceIdentifier;
        Activity.Current?.SetTag("correlation.id", correlationId);

        context.Response.OnCompleted(() =>
        {
            double elapsedMs = Stopwatch.GetElapsedTime(startTimestamp).TotalMilliseconds;
            string clientIp = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            string? clientId = context.Items.TryGetValue("ClientId", out object? value)
                ? value?.ToString()
                : context.User.FindFirst("clientId")?.Value;

            _logger.LogInformation(
                "HTTP {Method} {Path} {QueryString} responded {StatusCode} in {ElapsedMs} ms. " +
                "ClientIp {ClientIp}, ClientId {ClientId}, CorrelationId {CorrelationId}, TraceId {TraceId}",
                context.Request.Method,
                context.Request.Path.Value ?? string.Empty,
                context.Request.QueryString.Value ?? string.Empty,
                context.Response.StatusCode,
                elapsedMs,
                clientIp,
                clientId ?? string.Empty,
                correlationId,
                traceId);

            return Task.CompletedTask;
        });

        await _next(context).ConfigureAwait(false);
    }

    private static string GetCorrelationId(HttpContext context)
    {
        if (context.Request.Headers.TryGetValue(CorrelationHeaderName, out var headerValue))
        {
            string value = headerValue.ToString();
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value;
            }
        }

        return context.TraceIdentifier;
    }
}
