using System.Text.Json;
using EnterpriseERP.API.Data;
using EnterpriseERP.API.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EnterpriseERP.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [RequireRole(ErpRoles.Admin)]
    public sealed class DataImportsController : ControllerBase
    {
        private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
        {
            PropertyNameCaseInsensitive = true
        };

        private readonly AppDbContext _context;
        private readonly IImportJobQueue _jobQueue;
        private readonly ITenantContext _tenantContext;

        public DataImportsController(AppDbContext context, IImportJobQueue jobQueue, ITenantContext tenantContext)
        {
            _context = context;
            _jobQueue = jobQueue;
            _tenantContext = tenantContext;
        }

        [HttpPost("jobs")]
        [RequestSizeLimit(100_000_000)]
        public async Task<IActionResult> CreateJob([FromBody] DataImportBatchRequest request, CancellationToken cancellationToken)
        {
            var validation = ValidateRequest(request, int.MaxValue, enforceBatchLimit: false);
            if (validation != null) return validation;
            if (request.BatchSize < 1 || request.BatchSize > 100)
                return BadRequest(new { message = "Batch size must be from 1 to 100." });
            if (!_tenantContext.TenantId.HasValue)
                return Unauthorized(new { message = "Workspace context is missing." });

            var tenantId = _tenantContext.TenantId.Value;
            var maxRows = await _context.Tenants.AsNoTracking()
                .Where(tenant => tenant.TenantId == tenantId)
                .Select(tenant => tenant.SubscriptionPlan!.MaxImportRows)
                .FirstOrDefaultAsync(cancellationToken);
            if (maxRows <= 0 || request.Rows.Count > maxRows)
                return Conflict(new
                {
                    code = "IMPORT_QUOTA_EXCEEDED",
                    message = $"This workspace plan allows up to {maxRows:N0} rows per import."
                });

            if (request.BranchID.HasValue)
            {
                var branch = await _context.Branches.AsNoTracking()
                    .AnyAsync(item => item.BranchID == request.BranchID.Value && item.IsActive, cancellationToken);
                if (!branch) return BadRequest(new { message = "The selected branch does not exist or is inactive." });
            }

            if (request.WarehouseID.HasValue)
            {
                var warehouse = await _context.Warehouses.AsNoTracking()
                    .FirstOrDefaultAsync(item => item.WarehouseID == request.WarehouseID.Value, cancellationToken);
                if (warehouse == null) return BadRequest(new { message = "The selected warehouse does not exist." });
                if (request.BranchID.HasValue && warehouse.BranchID != request.BranchID)
                    return BadRequest(new { message = "The selected warehouse does not belong to the selected branch." });
            }

            var userId = ErpRoles.ResolveUserId(HttpContext);
            if (!userId.HasValue)
                return Unauthorized(new { message = "The authenticated user could not be resolved." });

            var job = new ImportJob
            {
                Entity = request.Entity,
                Status = "Queued",
                RequestJson = JsonSerializer.Serialize(request, JsonOptions),
                TotalRows = request.Rows.Count,
                BranchID = request.BranchID,
                WarehouseID = request.WarehouseID,
                AffectStock = request.AffectStock,
                BatchSize = request.BatchSize,
                CreatedByUserId = userId.Value
            };
            _context.ImportJobs.Add(job);
            await _context.SaveChangesAsync(cancellationToken);
            await _jobQueue.EnqueueAsync(job.ImportJobId, cancellationToken);

            return AcceptedAtAction(nameof(GetJob), new { id = job.ImportJobId }, new
            {
                id = job.ImportJobId,
                job.Status,
                job.TotalRows,
                job.ProcessedRows,
                job.ImportedRows,
                job.FailedRows,
                job.CreatedAt
            });
        }

        [HttpGet("jobs/{id:guid}")]
        public async Task<IActionResult> GetJob(
            Guid id,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 100,
            CancellationToken cancellationToken = default)
        {
            if (page < 1 || pageSize is < 1 or > 1000)
                return BadRequest(new { message = "Page must be positive and pageSize must be from 1 to 1000." });
            var job = await _context.ImportJobs.AsNoTracking()
                .Where(item => item.ImportJobId == id)
                .Select(item => new
                {
                    item.ImportJobId,
                    item.Entity,
                    item.Status,
                    item.TotalRows,
                    item.ProcessedRows,
                    item.ImportedRows,
                    item.FailedRows,
                    item.ErrorMessage,
                    item.CreatedAt,
                    item.UpdatedAt
                })
                .FirstOrDefaultAsync(cancellationToken);
            if (job == null) return NotFound(new { message = "Import job not found." });

            var failedRows = await _context.ImportJobRowResults.AsNoTracking()
                .Where(row => row.ImportJobId == id)
                .OrderBy(row => row.RowNumber)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(row => new { row.RowNumber, row.Message })
                .ToListAsync(cancellationToken);
            return Ok(new { job, page, pageSize, failedRows });
        }

        [HttpPost("preview")]
        public async Task<IActionResult> Preview([FromBody] DataImportBatchRequest request)
        {
            var validation = ValidateRequest(request);
            if (validation != null) return validation;

            var sample = request.Rows.Take(Math.Min(request.BatchSize, 100)).ToList();
            var results = new List<DataImportRowResult>(sample.Count);
            for (var index = 0; index < sample.Count; index++)
            {
                string? error;
                try
                {
                    error = await ValidateRowAsync(request, sample[index]);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    error = GetSafeRowError(exception);
                }
                results.Add(new DataImportRowResult(index + 1, error == null, error));
            }

            return Ok(new
            {
                entity = request.Entity,
                previewed = sample.Count,
                valid = results.Count(result => result.Success),
                invalid = results.Count(result => !result.Success),
                rows = results
            });
        }

        [HttpPost("batch")]
        public async Task<IActionResult> ImportBatch([FromBody] DataImportBatchRequest request)
        {
            var validation = ValidateRequest(request);
            if (validation != null) return validation;

            if (request.BranchID.HasValue)
            {
                var branch = await _context.Branches.AsNoTracking()
                    .AnyAsync(item => item.BranchID == request.BranchID.Value && item.IsActive);
                if (!branch) return BadRequest(new { message = "The selected branch does not exist or is inactive." });
                Request.Headers[ErpBranch.HeaderName] = request.BranchID.Value.ToString();
            }
            else
            {
                Request.Headers.Remove(ErpBranch.HeaderName);
            }

            if (request.WarehouseID.HasValue)
            {
                var warehouse = await _context.Warehouses.AsNoTracking()
                    .FirstOrDefaultAsync(item => item.WarehouseID == request.WarehouseID.Value);
                if (warehouse == null) return BadRequest(new { message = "The selected warehouse does not exist." });
                if (request.BranchID.HasValue && warehouse.BranchID != request.BranchID)
                    return BadRequest(new { message = "The selected warehouse does not belong to the selected branch." });
            }

            var results = new List<DataImportRowResult>(request.Rows.Count);
            var imported = 0;
            for (var index = 0; index < request.Rows.Count; index++)
            {
                var row = request.Rows[index];
                try
                {
                    var rowError = await ValidateRowAsync(request, row);
                    if (rowError != null)
                    {
                        results.Add(new DataImportRowResult(index + 1, false, rowError));
                        continue;
                    }

                    await ImportRowAsync(request, row);
                    imported++;
                        results.Add(new DataImportRowResult(index + 1, true, "Imported."));
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    _context.ChangeTracker.Clear();
                    results.Add(new DataImportRowResult(index + 1, false, GetSafeRowError(exception)));
                }
            }

            return Ok(new
            {
                entity = request.Entity,
                attempted = request.Rows.Count,
                imported,
                skipped = request.Rows.Count - imported,
                results
            });
        }

        private IActionResult? ValidateRequest(
            DataImportBatchRequest request,
            int maxRows = 100,
            bool enforceBatchLimit = true)
        {
            if (request.Rows == null || request.Rows.Count == 0 || request.Rows.Count > maxRows)
                return BadRequest(new { message = $"Rows must contain between 1 and {maxRows:N0} records." });
            if (request.BatchSize < 1 || request.BatchSize > 100)
                return BadRequest(new { message = "Batch size must be from 1 to 100." });
            if (enforceBatchLimit && request.Rows.Count > request.BatchSize)
                return BadRequest(new { message = "The row count exceeds the batch size." });
            if (!new[] { "Products", "ProductPrices", "StockMovements", "Invoices" }
                    .Contains(request.Entity, StringComparer.OrdinalIgnoreCase))
                return BadRequest(new { message = "Unsupported entity. Supported entities: Products, ProductPrices, StockMovements, Invoices." });
            return null;
        }

        private async Task<string?> ValidateRowAsync(DataImportBatchRequest request, JsonElement row)
        {
            if (row.ValueKind != JsonValueKind.Object)
                return "The row must be a JSON object.";

            if (request.Entity.Equals("Products", StringComparison.OrdinalIgnoreCase))
            {
                var product = Deserialize<Product>(row);
                if (string.IsNullOrWhiteSpace(product.SKU) || string.IsNullOrWhiteSpace(product.ProductName))
                    return "SKU and product name are required.";
                if (product.StockQuantity != 0)
                    return "Do not import on-hand quantity in the product file; use StockMovements for opening balances.";
                if (await _context.Products.AnyAsync(item => item.SKU == product.SKU))
                    return $"SKU '{product.SKU}' already exists.";
            }
            else if (request.Entity.Equals("ProductPrices", StringComparison.OrdinalIgnoreCase))
            {
                var price = Deserialize<ProductPriceRequest>(row);
                if (price.ProductID <= 0 || price.UnitPrice < 0 || string.IsNullOrWhiteSpace(price.PriceTier))
                    return "Product ID, price tier, and a non-negative unit price are required.";
                if (!await _context.Products.AnyAsync(item => item.ProductID == price.ProductID && item.IsActive))
                    return $"Product #{price.ProductID} does not exist or is inactive.";
            }
            else if (request.Entity.Equals("StockMovements", StringComparison.OrdinalIgnoreCase))
            {
                var movement = Deserialize<ImportStockMovementRow>(row);
                if (movement.ProductID <= 0 || movement.Quantity <= 0)
                    return "Product ID and a positive quantity are required.";
                if (!await _context.Products.AnyAsync(item => item.ProductID == movement.ProductID && item.IsActive))
                    return $"Product #{movement.ProductID} does not exist or is inactive.";
                if (!new[] { "StockIn", "StockOut", "Transfer" }.Contains(movement.MovementType, StringComparer.OrdinalIgnoreCase))
                    return "Movement type must be StockIn, StockOut, or Transfer.";
                var stockIn = movement.MovementType.Equals("StockIn", StringComparison.OrdinalIgnoreCase);
                var stockOut = movement.MovementType.Equals("StockOut", StringComparison.OrdinalIgnoreCase);
                var source = movement.SourceWarehouseID ?? (stockOut ? request.WarehouseID : null);
                var destination = movement.DestinationWarehouseID ?? (stockIn ? request.WarehouseID : null);
                if ((stockIn && (!destination.HasValue || source.HasValue)) ||
                    (stockOut && (!source.HasValue || destination.HasValue)) ||
                    (!stockIn && !stockOut && (!source.HasValue || !destination.HasValue || source == destination)))
                    return "Specify source and destination warehouses matching the movement type.";

                if (!request.AffectStock)
                {
                    var warehouseIds = new[] { source, destination }
                        .Where(id => id.HasValue)
                        .Select(id => id!.Value)
                        .Distinct()
                        .ToList();
                    var validWarehouseCount = await _context.Warehouses.CountAsync(warehouse =>
                        warehouseIds.Contains(warehouse.WarehouseID) &&
                        warehouse.BranchID.HasValue &&
                        _context.Branches.Any(branch => branch.BranchID == warehouse.BranchID && branch.IsActive));
                    if (validWarehouseCount != warehouseIds.Count)
                        return "This historical row references a warehouse that does not exist or is not linked to an active branch.";
                    return null;
                }
            }
            else if (request.Entity.Equals("Invoices", StringComparison.OrdinalIgnoreCase))
            {
                var invoice = Deserialize<CreateInvoiceDto>(row);
                if (invoice.CustomerID <= 0 || invoice.Items == null || invoice.Items.Count == 0)
                    return "Customer ID and at least one invoice line are required.";
                invoice.BranchID ??= request.BranchID;
                if (invoice.WarehouseID <= 0 && request.WarehouseID.HasValue) invoice.WarehouseID = request.WarehouseID.Value;
                if (invoice.WarehouseID <= 0)
                    return "An invoice warehouse is required.";
                var warehouse = await _context.Warehouses.AsNoTracking()
                    .FirstOrDefaultAsync(item => item.WarehouseID == invoice.WarehouseID);
                if (warehouse == null || !warehouse.BranchID.HasValue)
                    return "The warehouse does not exist or is not linked to a branch.";
                if (invoice.BranchID.HasValue && warehouse.BranchID != invoice.BranchID)
                    return "The selected warehouse does not belong to the selected branch.";
            }

            return null;
        }

        private async Task ImportRowAsync(DataImportBatchRequest request, JsonElement row)
        {
            if (request.Entity.Equals("Products", StringComparison.OrdinalIgnoreCase))
            {
                var product = Deserialize<Product>(row);
                var controller = CreateController<ProductsController>();
                var result = await controller.PostProduct(product);
                EnsureSuccess(result.Result);
                return;
            }

            if (request.Entity.Equals("ProductPrices", StringComparison.OrdinalIgnoreCase))
            {
                var price = Deserialize<ProductPriceRequest>(row);
                price.BranchID ??= request.BranchID;
                var controller = CreateController<ProductPricesController>();
                var result = await controller.CreateProductPrice(price);
                EnsureSuccess(result.Result);
                return;
            }

            if (request.Entity.Equals("StockMovements", StringComparison.OrdinalIgnoreCase))
            {
                var imported = Deserialize<ImportStockMovementRow>(row);
                if (!request.AffectStock)
                {
                    var source = imported.SourceWarehouseID;
                    var destination = imported.DestinationWarehouseID;
                    if (!source.HasValue && imported.MovementType.Equals("StockOut", StringComparison.OrdinalIgnoreCase))
                        source = request.WarehouseID;
                    if (!destination.HasValue && imported.MovementType.Equals("StockIn", StringComparison.OrdinalIgnoreCase))
                        destination = request.WarehouseID;
                    var historical = new StockMovement
                    {
                        ProductID = imported.ProductID,
                        MovementType = imported.MovementType,
                        SourceWarehouseID = source,
                        DestinationWarehouseID = destination,
                        Quantity = imported.Quantity,
                        Reference = imported.Reference,
                        Reason = string.IsNullOrWhiteSpace(imported.Reason)
                            ? "Historical import — no change to current on-hand balance"
                            : $"{imported.Reason} (historical import — no change to current on-hand balance)",
                        CreatedAt = imported.CreatedAt ?? DateTime.Now,
                        CreatedBy = ErpRoles.ResolveActorName(HttpContext)
                    };
                    await using var transaction = await _context.Database.BeginTransactionAsync();
                    _context.StockMovements.Add(historical);
                    await _context.SaveChangesAsync();
                    await AuditHelper.LogAsync(_context, "IMPORT", "StockMovement", historical.StockMovementID.ToString(),
                        $"Historical stock movement imported without changing on-hand balances: {historical.MovementType}, product #{historical.ProductID}, quantity {historical.Quantity}.",
                        ErpRoles.ResolveActorName(HttpContext));
                    await transaction.CommitAsync();
                    return;
                }

                var stockIn = imported.MovementType.Equals("StockIn", StringComparison.OrdinalIgnoreCase);
                var stockOut = imported.MovementType.Equals("StockOut", StringComparison.OrdinalIgnoreCase);
                var controller = CreateController<StockMovementsController>();
                var result = await controller.CreateStockMovement(new CreateStockMovementRequest
                {
                    ProductID = imported.ProductID,
                    MovementType = imported.MovementType,
                    SourceWarehouseID = imported.SourceWarehouseID ?? (stockOut ? request.WarehouseID : null),
                    DestinationWarehouseID = imported.DestinationWarehouseID ?? (stockIn ? request.WarehouseID : null),
                    Quantity = imported.Quantity,
                    Reference = imported.Reference,
                    Reason = imported.Reason
                });
                EnsureSuccess(result.Result);
                return;
            }

            var invoice = Deserialize<CreateInvoiceDto>(row);
            invoice.BranchID ??= request.BranchID;
            if (invoice.WarehouseID <= 0 && request.WarehouseID.HasValue) invoice.WarehouseID = request.WarehouseID.Value;
            invoice.AffectStock = request.AffectStock;
            var invoiceController = CreateController<InvoicesController>();
            var invoiceResult = await invoiceController.PostInvoice(invoice);
            EnsureSuccess(invoiceResult.Result);
        }

        private T CreateController<T>() where T : ControllerBase
        {
            var controller = ActivatorUtilities.CreateInstance<T>(HttpContext.RequestServices);
            controller.ControllerContext = ControllerContext;
            return controller;
        }

        private static T Deserialize<T>(JsonElement row) =>
            row.Deserialize<T>(JsonOptions) ?? throw new InvalidOperationException("Could not read the row data.");

        private static void EnsureSuccess(IActionResult? result)
        {
            if (result == null) return;
            var statusCode = (result as IStatusCodeActionResult)?.StatusCode;
            if (statusCode.HasValue && statusCode.Value >= 400)
            {
                var value = (result as ObjectResult)?.Value;
                var message = value == null ? null : JsonSerializer.SerializeToElement(value).TryGetProperty("message", out var messageProperty)
                    ? messageProperty.GetString()
                    : null;
                    throw new InvalidOperationException(message ?? $"The business endpoint rejected this row (HTTP {statusCode.Value}).");
            }
        }

        private static string GetSafeRowError(Exception exception) => exception switch
        {
            InvalidOperationException => exception.Message,
            JsonException => "The row data is invalid or does not match the selected entity.",
            _ => "The row could not be saved because of a data conflict or database constraint. Check references and values, then retry."
        };
    }

    public sealed class DataImportBatchRequest
    {
        public string Entity { get; set; } = string.Empty;
        public List<JsonElement> Rows { get; set; } = new();
        public int? BranchID { get; set; }
        public int? WarehouseID { get; set; }
        public bool AffectStock { get; set; }
        public int BatchSize { get; set; } = 50;
    }

    public sealed record DataImportRowResult(int RowNumber, bool Success, string? Message);

    public sealed class ImportStockMovementRow
    {
        public int ProductID { get; set; }
        public string MovementType { get; set; } = string.Empty;
        public int? SourceWarehouseID { get; set; }
        public int? DestinationWarehouseID { get; set; }
        public decimal Quantity { get; set; }
        public string? Reference { get; set; }
        public string? Reason { get; set; }
        public DateTime? CreatedAt { get; set; }
    }
}
