using EnterpriseERP.API.Data;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace EnterpriseERP.API.Services;

public sealed class ApiExceptionHandler : IExceptionHandler
{
    private readonly ILogger<ApiExceptionHandler> _logger;

    public ApiExceptionHandler(ILogger<ApiExceptionHandler> logger)
    {
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (httpContext.Response.HasStarted)
            return false;

        var (status, code, title) = exception switch
        {
            TenantQuotaExceededException quota when quota.Code is "TENANT_SUSPENDED" or "TRIAL_EXPIRED" =>
                (StatusCodes.Status403Forbidden, quota.Code, quota.Message),
            TenantQuotaExceededException quota =>
                (StatusCodes.Status409Conflict, quota.Code, quota.Message),
            _ => (StatusCodes.Status500InternalServerError, "INTERNAL_ERROR", "An unexpected server error occurred.")
        };

        if (status >= 500)
            _logger.LogError(exception, "Unhandled API exception at {Path}", httpContext.Request.Path);
        else
            _logger.LogInformation("API request rejected with {Code} at {Path}", code, httpContext.Request.Path);

        httpContext.Response.StatusCode = status;
        await httpContext.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = status,
            Title = title,
            Type = $"https://httpstatuses.com/{status}",
            Extensions = { ["code"] = code }
        }, cancellationToken);
        return true;
    }
}
