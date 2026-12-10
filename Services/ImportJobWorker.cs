using System.Security.Claims;
using System.Text.Json;
using EnterpriseERP.API.Controllers;
using EnterpriseERP.API.Data;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseERP.API.Services;

public sealed class ImportJobWorker : BackgroundService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly IImportJobQueue _queue;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ImportJobWorker> _logger;

    public ImportJobWorker(
        IImportJobQueue queue,
        IServiceScopeFactory scopeFactory,
        ILogger<ImportJobWorker> logger)
    {
        _queue = queue;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await RequeuePendingJobsAsync(stoppingToken);
        await foreach (var jobId in _queue.ReadAllAsync(stoppingToken))
        {
            try
            {
                await ProcessJobAsync(jobId, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Import job {ImportJobId} failed.", jobId);
                await MarkJobFailedAsync(jobId, exception, stoppingToken);
            }
        }
    }

    private async Task RequeuePendingJobsAsync(CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var pendingIds = await db.ImportJobs.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(job => job.Status == "Queued" || job.Status == "Processing")
            .OrderBy(job => job.CreatedAt)
            .Select(job => job.ImportJobId)
            .ToListAsync(cancellationToken);

        foreach (var jobId in pendingIds)
            await _queue.EnqueueAsync(jobId, cancellationToken);
    }

    private async Task ProcessJobAsync(Guid jobId, CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var tenantContext = scope.ServiceProvider.GetRequiredService<ITenantContext>();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var job = await db.ImportJobs.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.ImportJobId == jobId, cancellationToken);
        if (job == null || job.Status is "Completed" or "Failed")
            return;

        tenantContext.SetTenantId(job.TenantId);
        job = await db.ImportJobs.FirstOrDefaultAsync(item => item.ImportJobId == jobId, cancellationToken);
        if (job == null)
            return;

        var request = JsonSerializer.Deserialize<DataImportBatchRequest>(job.RequestJson, JsonOptions)
            ?? throw new InvalidOperationException("The saved import request could not be read.");
        job.Status = "Processing";
        job.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);

        for (var offset = job.ProcessedRows; offset < request.Rows.Count; offset += job.BatchSize)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var rows = request.Rows.Skip(offset).Take(job.BatchSize).ToList();
            var batch = new DataImportBatchRequest
            {
                Entity = request.Entity,
                Rows = rows,
                BranchID = request.BranchID,
                WarehouseID = request.WarehouseID,
                AffectStock = request.AffectStock,
                BatchSize = job.BatchSize
            };
            var result = await ExecuteBatchAsync(scope.ServiceProvider, batch, job, cancellationToken);
            var rowResults = ReadRowResults(result, offset, jobId);
            var imported = ReadInteger(result, "imported");

            db.ChangeTracker.Clear();
            job = await db.ImportJobs.FirstAsync(item => item.ImportJobId == jobId, cancellationToken);
            job.ProcessedRows = Math.Min(offset + rows.Count, job.TotalRows);
            job.ImportedRows += imported;
            job.FailedRows += rows.Count - imported;
            job.UpdatedAt = DateTime.UtcNow;
            db.ImportJobRowResults.AddRange(rowResults.Where(row => !string.IsNullOrEmpty(row.Message)));
            await db.SaveChangesAsync(cancellationToken);
        }

        job = await db.ImportJobs.FirstAsync(item => item.ImportJobId == jobId, cancellationToken);
        job.Status = "Completed";
        job.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
    }

    private static async Task<JsonElement> ExecuteBatchAsync(
        IServiceProvider services,
        DataImportBatchRequest batch,
        ImportJob job,
        CancellationToken cancellationToken)
    {
        var controller = ActivatorUtilities.CreateInstance<DataImportsController>(services);
        var httpContext = new DefaultHttpContext
        {
            RequestServices = services,
            RequestAborted = cancellationToken,
            User = CreateWorkerPrincipal(job)
        };
        if (batch.BranchID.HasValue)
            httpContext.Request.Headers[ErpBranch.HeaderName] = batch.BranchID.Value.ToString();

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = httpContext,
            RouteData = new RouteData()
        };

        var actionResult = await controller.ImportBatch(batch);
        if (actionResult is not ObjectResult objectResult)
            throw new InvalidOperationException("The import batch returned an unexpected response.");

        var statusCode = (actionResult as IStatusCodeActionResult)?.StatusCode;
        if (statusCode.HasValue && statusCode.Value >= StatusCodes.Status400BadRequest)
        {
            var errorJson = JsonSerializer.SerializeToElement(objectResult.Value, JsonOptions);
            var message = errorJson.TryGetProperty("message", out var messageProperty)
                ? messageProperty.GetString()
                : null;
            throw new InvalidOperationException(message ?? $"Import batch failed with HTTP {statusCode.Value}.");
        }

        return JsonSerializer.SerializeToElement(objectResult.Value, JsonOptions);
    }

    private static ClaimsPrincipal CreateWorkerPrincipal(ImportJob job) =>
        new(new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, job.CreatedByUserId.ToString()),
            new Claim(ClaimTypes.Name, "Import job"),
            new Claim("fullName", "Import job"),
            new Claim(ClaimTypes.Role, ErpRoles.Admin),
            new Claim("tenant_id", job.TenantId.ToString())
        }, "ImportJob"));

    private static int ReadInteger(JsonElement result, string propertyName) =>
        result.TryGetProperty(propertyName, out var property) && property.TryGetInt32(out var value)
            ? value
            : 0;

    private static List<ImportJobRowResult> ReadRowResults(JsonElement result, int offset, Guid jobId)
    {
        var rows = new List<ImportJobRowResult>();
        if (!result.TryGetProperty("results", out var results) || results.ValueKind != JsonValueKind.Array)
            return rows;

        foreach (var row in results.EnumerateArray())
        {
            if (!row.TryGetProperty("success", out var success) || success.GetBoolean())
                continue;
            var rowNumber = row.TryGetProperty("rowNumber", out var number) && number.TryGetInt32(out var localNumber)
                ? localNumber
                : 0;
            var message = row.TryGetProperty("message", out var detail) ? detail.GetString() : null;
            rows.Add(new ImportJobRowResult
            {
                ImportJobId = jobId,
                RowNumber = offset + rowNumber,
                Message = message ?? "The row could not be imported."
            });
        }

        return rows;
    }

    private async Task MarkJobFailedAsync(Guid jobId, Exception exception, CancellationToken cancellationToken)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var tenantContext = scope.ServiceProvider.GetRequiredService<ITenantContext>();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var snapshot = await db.ImportJobs.IgnoreQueryFilters().AsNoTracking()
                .FirstOrDefaultAsync(item => item.ImportJobId == jobId, cancellationToken);
            if (snapshot == null)
                return;
            tenantContext.SetTenantId(snapshot.TenantId);
            var job = await db.ImportJobs.FirstOrDefaultAsync(item => item.ImportJobId == jobId, cancellationToken);
            if (job == null)
                return;
            job.Status = "Failed";
            job.ErrorMessage = exception is InvalidOperationException
                ? exception.Message
                : "The import stopped because of an internal processing error.";
            job.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception persistenceException) when (persistenceException is not OperationCanceledException)
        {
            _logger.LogError(persistenceException, "Could not persist failure state for import job {ImportJobId}.", jobId);
        }
    }
}
