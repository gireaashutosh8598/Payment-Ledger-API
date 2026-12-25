using System.Security.Claims;
using AutomatedFinancialLedgerAPI.Data;
using AutomatedFinancialLedgerAPI.Domain.Entities;

namespace AutomatedFinancialLedgerAPI.Middleware;

/// <summary>
/// Records successful mutating requests without capturing request bodies,
/// credentials, tokens, or other sensitive values.
/// </summary>
public sealed class AuditMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<AuditMiddleware> _logger;

    public AuditMiddleware(RequestDelegate next, ILogger<AuditMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, LedgerDbContext db)
    {
        await _next(context);

        var isMutating = HttpMethods.IsPost(context.Request.Method) ||
                         HttpMethods.IsPut(context.Request.Method) ||
                         HttpMethods.IsPatch(context.Request.Method) ||
                         HttpMethods.IsDelete(context.Request.Method);
        var isSuccessful = context.Response.StatusCode is >= 200 and < 300;

        if (!isMutating || !isSuccessful)
            return;

        try
        {
            var actorId = context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "Anonymous";
            var userAgent = context.Request.Headers.UserAgent.ToString();
            db.AuditLogs.Add(new AuditLog
            {
                ActorId = actorId,
                Action = context.Request.Method,
                EntityType = DeriveEntityType(context.Request.Path),
                EntityId = DeriveEntityId(context.Request.Path),
                CorrelationId = context.TraceIdentifier,
                IpAddress = context.Connection.RemoteIpAddress?.ToString(),
                UserAgent = userAgent.Length > 500 ? userAgent[..500] : userAgent,
                CreatedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync(context.RequestAborted);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Could not write audit log for {Method} {Path}",
                context.Request.Method, context.Request.Path);
        }
    }

    private static string DeriveEntityType(PathString path)
    {
        var value = path.Value ?? string.Empty;
        if (value.Contains("/payments", StringComparison.OrdinalIgnoreCase)) return "Payment";
        if (value.Contains("/accounts", StringComparison.OrdinalIgnoreCase)) return "Account";
        if (value.Contains("/ledger", StringComparison.OrdinalIgnoreCase)) return "Ledger";
        if (value.Contains("/auth", StringComparison.OrdinalIgnoreCase)) return "Authentication";
        return "Unknown";
    }

    private static int? DeriveEntityId(PathString path)
    {
        var segments = (path.Value ?? string.Empty)
            .Split('/', StringSplitOptions.RemoveEmptyEntries);

        foreach (var segment in segments.Reverse())
        {
            if (int.TryParse(segment, out var id))
                return id;
        }

        return null;
    }
}
