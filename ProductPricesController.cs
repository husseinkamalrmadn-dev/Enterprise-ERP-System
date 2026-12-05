using EnterpriseERP.API.Data;
using EnterpriseERP.API.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseERP.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [RequireRole(ErpRoles.Admin, ErpRoles.Accountant, ErpRoles.Sales)]
    public class ProductPricesController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly BranchAccessService _branchAccess;

        public ProductPricesController(AppDbContext context, BranchAccessService branchAccess)
        {
            _context = context;
            _branchAccess = branchAccess;
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<ProductPrice>>> GetProductPrices(
            [FromQuery] int? productId = null,
            [FromQuery] int? customerId = null,
            [FromQuery] int? branchId = null)
        {
            var effectiveBranchId = ErpBranch.ResolveBranchId(HttpContext, branchId);
            var query = _context.ProductPrices.AsNoTracking().AsQueryable();

            if (productId.HasValue)
            {
                query = query.Where(price => price.ProductID == productId.Value);
            }

            if (customerId.HasValue)
            {
                query = query.Where(price => price.CustomerID == null || price.CustomerID == customerId.Value);
            }
            else if (ErpRoles.ResolveRole(HttpContext) != ErpRoles.Admin)
            {
                query = query.Where(price => price.CustomerID == null);
            }

            if (effectiveBranchId.HasValue)
            {
                if (!await _branchAccess.CanAccessBranchAsync(HttpContext, effectiveBranchId.Value))
                {
                    return StatusCode(StatusCodes.Status403Forbidden, new { message = "غير مصرح لك بالوصول إلى أسعار هذا الفرع." });
                }

                query = query.Where(price => price.BranchID == null || price.BranchID == effectiveBranchId.Value);
            }
            else if (ErpRoles.ResolveRole(HttpContext) != ErpRoles.Admin)
            {
                var accessibleBranchIds = await _branchAccess.GetAccessibleBranchIdsAsync(HttpContext);
                query = query.Where(price => price.BranchID == null ||
                    (price.BranchID.HasValue && accessibleBranchIds.Contains(price.BranchID.Value)));
            }

            if (ErpRoles.ResolveRole(HttpContext) != ErpRoles.Admin)
            {
                query = query.Where(price => price.IsActive);
            }

            return await query.OrderBy(price => price.ProductID)
                .ThenBy(price => price.PriceTier)
                .ToListAsync();
        }

        [HttpPost]
        [RequireRole(ErpRoles.Admin)]
        public async Task<ActionResult<ProductPrice>> CreateProductPrice([FromBody] ProductPriceRequest request)
        {
            var validation = await ValidateRequestAsync(request);
            if (validation != null)
            {
                return validation;
            }

            var price = new ProductPrice
            {
                ProductID = request.ProductID,
                CustomerID = request.CustomerID,
                BranchID = ErpBranch.ResolveBranchId(HttpContext, request.BranchID),
                PriceTier = PricingEngine.NormalizePriceTier(request.PriceTier),
                CurrencyCode = request.CurrencyCode.Trim().ToUpperInvariant(),
                UnitPrice = Math.Round(request.UnitPrice, 3, MidpointRounding.AwayFromZero),
                IsActive = request.IsActive,
                CreatedBy = ErpRoles.ResolveActorName(HttpContext)
            };

            if (await HasDuplicatePriceAsync(price, null))
            {
                return Conflict(new { message = "يوجد سعر مسجل مسبقاً للصنف والعميل والفرع ودرجة السعر المحددة." });
            }

            await using var transaction = await _context.Database.BeginTransactionAsync();
            _context.ProductPrices.Add(price);
            await _context.SaveChangesAsync();
            AddAuditLog("CREATE", price, $"Added {price.PriceTier} price for product #{price.ProductID}.");
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            return CreatedAtAction(nameof(GetProductPrices), new { productId = price.ProductID, customerId = price.CustomerID, branchId = price.BranchID }, price);
        }

        [HttpPut("{id:int}")]
        [RequireRole(ErpRoles.Admin)]
        public async Task<IActionResult> UpdateProductPrice(int id, [FromBody] ProductPriceRequest request)
        {
            if (id <= 0)
            {
                return BadRequest(new { message = "معرّف السعر غير صالح." });
            }

            var price = await _context.ProductPrices.FindAsync(id);
            if (price == null)
            {
                return NotFound(new { message = "السعر المطلوب غير موجود." });
            }

            var validation = await ValidateRequestAsync(request);
            if (validation != null)
            {
                return validation;
            }

            var branchId = ErpBranch.ResolveBranchId(HttpContext, request.BranchID);
            var candidate = new ProductPrice
            {
                ProductID = request.ProductID,
                CustomerID = request.CustomerID,
                BranchID = branchId,
                PriceTier = PricingEngine.NormalizePriceTier(request.PriceTier),
                CurrencyCode = request.CurrencyCode.Trim().ToUpperInvariant()
            };
            if (await HasDuplicatePriceAsync(candidate, id))
            {
                return Conflict(new { message = "يوجد سعر مسجل مسبقاً للصنف والعميل والفرع ودرجة السعر المحددة." });
            }

            price.ProductID = candidate.ProductID;
            price.CustomerID = candidate.CustomerID;
            price.BranchID = candidate.BranchID;
            price.PriceTier = candidate.PriceTier;
            price.CurrencyCode = candidate.CurrencyCode;
            price.UnitPrice = Math.Round(request.UnitPrice, 3, MidpointRounding.AwayFromZero);
            price.IsActive = request.IsActive;
            price.UpdatedAt = DateTime.Now;
            price.UpdatedBy = ErpRoles.ResolveActorName(HttpContext);

            await using var transaction = await _context.Database.BeginTransactionAsync();
            AddAuditLog("UPDATE", price, $"Updated {price.PriceTier} price for product #{price.ProductID}.");
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            return NoContent();
        }

        [HttpDelete("{id:int}")]
        [RequireRole(ErpRoles.Admin)]
        public async Task<IActionResult> DeleteProductPrice(int id)
        {
            var price = await _context.ProductPrices.FindAsync(id);
            if (price == null)
            {
                return NotFound(new { message = "السعر المطلوب غير موجود." });
            }

            await using var transaction = await _context.Database.BeginTransactionAsync();
            AddAuditLog("DELETE", price, $"Deleted {price.PriceTier} price for product #{price.ProductID}.");
            _context.ProductPrices.Remove(price);
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            return NoContent();
        }

        private async Task<ActionResult?> ValidateRequestAsync(ProductPriceRequest request)
        {
            if (request.ProductID <= 0 ||
                (request.CustomerID.HasValue && request.CustomerID.Value <= 0) ||
                (request.BranchID.HasValue && request.BranchID.Value <= 0) ||
                request.UnitPrice < 0m)
            {
                return BadRequest(new { message = "معرّفات الصنف أو العميل أو الفرع غير صالحة، ويجب ألا يكون السعر سالباً." });
            }

            if (string.IsNullOrWhiteSpace(request.PriceTier) ||
                !PricingEngine.ValidPriceTiers.Contains(request.PriceTier.Trim()))
            {
                return BadRequest(new { message = "درجة السعر غير صالحة. القيم المسموحة: Retail, Wholesale, Special, Custom." });
            }

            if (string.IsNullOrWhiteSpace(request.CurrencyCode))
            {
                return BadRequest(new { message = "رمز العملة مطلوب." });
            }

            var currency = PricingEngine.ResolveCurrency(request.CurrencyCode, null);
            if (!currency.IsValid)
            {
                return BadRequest(new { message = currency.ErrorMessage });
            }

            if (!await _context.Products.AnyAsync(product => product.ProductID == request.ProductID && product.IsActive))
            {
                return BadRequest(new { message = "الصنف غير موجود أو غير نشط." });
            }

            if (request.CustomerID.HasValue &&
                !await _context.Customers.AnyAsync(customer => customer.CustomerID == request.CustomerID.Value))
            {
                return BadRequest(new { message = "العميل المحدد غير موجود." });
            }

            var branchId = ErpBranch.ResolveBranchId(HttpContext, request.BranchID);
            if (branchId.HasValue &&
                !await _context.Branches.AnyAsync(branch => branch.BranchID == branchId.Value && branch.IsActive))
            {
                return BadRequest(new { message = "الفرع المحدد غير موجود أو غير نشط." });
            }

            return null;
        }

        private Task<bool> HasDuplicatePriceAsync(ProductPrice candidate, int? excludeId) =>
            _context.ProductPrices.AnyAsync(price =>
                price.ProductID == candidate.ProductID &&
                price.PriceTier == candidate.PriceTier &&
                price.CustomerID == candidate.CustomerID &&
                price.BranchID == candidate.BranchID &&
                (!excludeId.HasValue || price.ProductPriceID != excludeId.Value));

        private void AddAuditLog(string action, ProductPrice price, string details)
        {
            _context.AuditLogs.Add(new AuditLog
            {
                Action = action,
                EntityName = "ProductPrice",
                EntityID = price.ProductPriceID.ToString(),
                Timestamp = DateTime.Now,
                PerformedBy = ErpRoles.ResolveActorName(HttpContext),
                Details = details
            });
        }
    }

    public sealed class ProductPriceRequest
    {
        public int ProductID { get; set; }
        public int? CustomerID { get; set; }
        public int? BranchID { get; set; }
        public string PriceTier { get; set; } = "Retail";
        public string CurrencyCode { get; set; } = "KWD";
        public decimal UnitPrice { get; set; }
        public bool IsActive { get; set; } = true;
    }
}
