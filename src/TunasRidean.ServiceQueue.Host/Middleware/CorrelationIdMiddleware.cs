using System.Diagnostics;

namespace TunasRidean.ServiceQueue.Host.Middleware;

/// <summary>
/// Production observability middleware: propagates or generates X-Correlation-Id
/// and measures request latency via X-Response-Time-Ms.
/// </summary>
public class CorrelationIdMiddleware
{
    private const string CorrelationHeader = "X-Correlation-Id";
    private const string ResponseTimeHeader = "X-Response-Time-Ms";

    private readonly RequestDelegate _next;
    private readonly ILogger<CorrelationIdMiddleware> _logger;

    public CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = context.Request.Headers.TryGetValue(CorrelationHeader, out var incoming)
                            && !string.IsNullOrWhiteSpace(incoming)
            ? incoming.ToString().Trim()
            : Guid.NewGuid().ToString("N")[..12];

        context.TraceIdentifier = correlationId;
        var sw = Stopwatch.StartNew();

        context.Response.OnStarting(() =>
        {
            sw.Stop();
            context.Response.Headers[CorrelationHeader] = correlationId;
            context.Response.Headers[ResponseTimeHeader] = sw.ElapsedMilliseconds.ToString();
            return Task.CompletedTask;
        });

        using (_logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = correlationId }))
        {
            await _next(context);
        }
    }
}
