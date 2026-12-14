using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using EnterpriseERP.API.Data;
using EnterpriseERP.API.Services;

namespace EnterpriseERP.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class CustomersController : ControllerBase
    {
        private static readonly HashSet<string> ValidCustomerTiers = new(StringComparer.OrdinalIgnoreCase)
        {
            "Retail", "Wholesale", "VIP"
        };

        private readonly AppDbContext _context;

        public CustomersController(AppDbContext context)
        {
            _context = context;
        }

        // 1. GET: api/Customers
        [HttpGet]
        public async Task<ActionResult<IEnumerable<Customer>>> GetCustomers([FromQuery] string? search = null)
        {
            var query = _context.Customers.AsNoTracking().AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var s = search.Trim().ToLower();
                query = query.Where(c => 
                    c.CustomerName.ToLower().Contains(s) ||
                    (c.Phone != null && c.Phone.Contains(s)) ||
                    (c.Email != null && c.Email.ToLower().Contains(s)) ||
                    (c.TaxNumber != null && c.TaxNumber.Contains(s)));
            }

            return await query.OrderByDescending(c => c.CustomerID).ToListAsync();
        }

        // 2. GET: api/Customers/5
        [HttpGet("{id:int}")]
        public async Task<ActionResult<Customer>> GetCustomer(int id)
        {
            if (id <= 0)
            {
                return BadRequest(new { message = "Invalid customer ID provided." });
            }

            var customer = await _context.Customers.FindAsync(id);
            if (customer == null)
            {
                return NotFound(new { message = $"Customer with ID {id} was not found." });
            }

            return customer;
        }

        // 3. POST: api/Customers
        [HttpPost]
        [RequireRole(ErpRoles.Admin, ErpRoles.Accountant, ErpRoles.Sales)]
        public async Task<ActionResult<Customer>> PostCustomer(Customer customer)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            if (string.IsNullOrWhiteSpace(customer.CustomerName))
            {
                return BadRequest(new { message = "اسم العميل مطلوب إجبارياً." });
            }

            if (customer.CreditLimit < 0)
            {
                return BadRequest(new { message = "الحد الائتماني لا يمكن أن يكون سالباً." });
            }

            customer.CustomerTier = NormalizeCustomerTier(customer.CustomerTier);
            if (customer.CreatedAt == default)
            {
                customer.CreatedAt = DateTime.Now;
            }

            _context.Customers.Add(customer);
            await _context.SaveChangesAsync();

            var actor = ErpRoles.ResolveActorName(HttpContext);
            await AuditHelper.LogAsync(
                _context,
                "CREATE",
                "Customer",
                customer.CustomerID.ToString(),
                $"تم إضافة عميل جديد: {customer.CustomerName} (الفئة: {customer.CustomerTier}، الحد الائتماني: {customer.CreditLimit:N2})",
                actor
            );

            return CreatedAtAction(nameof(GetCustomer), new { id = customer.CustomerID }, customer);
        }

        // 4. PUT: api/Customers/5 - Explicit scalar tracking update
        [HttpPut("{id:int}")]
        [RequireRole(ErpRoles.Admin, ErpRoles.Accountant, ErpRoles.Sales)]
        public async Task<IActionResult> PutCustomer(int id, Customer customer)
        {
            if (id <= 0)
            {
                return BadRequest(new { message = "Invalid customer ID provided." });
            }

            if (string.IsNullOrWhiteSpace(customer.CustomerName))
            {
                return BadRequest(new { message = "اسم العميل مطلوب إجبارياً." });
            }

            if (customer.CreditLimit < 0)
            {
                return BadRequest(new { message = "الحد الائتماني لا يمكن أن يكون سالباً." });
            }

            var existing = await _context.Customers.FindAsync(id);
            if (existing == null)
            {
                return NotFound(new { message = $"Customer with ID {id} was not found." });
            }

            // Enforce ID alignment and preserve creation timestamp
            customer.CustomerID = id;
            customer.CustomerTier = NormalizeCustomerTier(customer.CustomerTier);
            if (customer.CreatedAt == default)
            {
                customer.CreatedAt = existing.CreatedAt;
            }

            // Map scalar fields directly to avoid entity state conflicts
            _context.Entry(existing).CurrentValues.SetValues(customer);
            await _context.SaveChangesAsync();

            var actor = ErpRoles.ResolveActorName(HttpContext);
            await AuditHelper.LogAsync(
                _context,
                "UPDATE",
                "Customer",
                id.ToString(),
                $"تم تعديل بيانات العميل: {customer.CustomerName} (الفئة: {customer.CustomerTier}، الحد الائتماني: {customer.CreditLimit:N2})",
                actor
            );

            return NoContent(); // 204
        }

        // 5. DELETE: api/Customers/5 - Safe deletion with FK integrity checks
        [HttpDelete("{id:int}")]
        [RequireRole(ErpRoles.Admin)]
        public async Task<IActionResult> DeleteCustomer(int id)
        {
            if (id <= 0)
            {
                return BadRequest(new { message = "Invalid customer ID provided." });
            }

            var customer = await _context.Customers.FindAsync(id);
            if (customer == null)
            {
                return NotFound(new { message = $"Customer with ID {id} was not found." });
            }

            // Check if active sales orders or commercial invoices are attached to this customer
            var hasActiveOrders = await _context.SalesOrders.AnyAsync(o => o.CustomerID == id);
            var hasInvoices = await _context.Invoices.AnyAsync(i => i.CustomerID == id);
            if (hasActiveOrders || hasInvoices)
            {
                return BadRequest(new { message = $"لا يمكن حذف العميل #{id} لوجود أوامر بيع أو فواتير مرتبطة بحسابه." });
            }

            _context.Customers.Remove(customer);
            await _context.SaveChangesAsync();

            var actor = ErpRoles.ResolveActorName(HttpContext);
            await AuditHelper.LogAsync(
                _context,
                "DELETE",
                "Customer",
                id.ToString(),
                $"تم حذف العميل: {customer.CustomerName}",
                actor
            );

            return NoContent(); // 204
        }

        // 6. GET: api/Customers/5/CreditStatus - Advanced Credit Control & Real-time Balance
        [HttpGet("{id:int}/CreditStatus")]
        public async Task<ActionResult<object>> GetCustomerCreditStatus(int id)
        {
            if (id <= 0)
            {
                return BadRequest(new { message = "معرّف العميل غير صالح." });
            }

            var customer = await _context.Customers.FindAsync(id);
            if (customer == null)
            {
                return NotFound(new { message = $"العميل #{id} غير موجود." });
            }

            // Sum remaining balance across all open credit invoices
            var openInvoices = await _context.Invoices
                .AsNoTracking()
                .Where(i => i.CustomerID == id && 
                            i.DocumentType == "Invoice" && 
                            i.Status != "Paid" && 
                            i.Status != "Voided/Returned" && 
                            i.Status != "Draft")
                .ToListAsync();

            var currentOpenBalance = openInvoices.Sum(i => i.RemainingBalance);
            var creditLimit = customer.CreditLimit;
            var availableCredit = Math.Max(0m, creditLimit - currentOpenBalance);
            var isLimitExceeded = creditLimit > 0 && currentOpenBalance > creditLimit;
            var creditUsagePercent = creditLimit > 0 ? Math.Round((currentOpenBalance / creditLimit) * 100m, 2) : 0m;

            return Ok(new
            {
                customerId = customer.CustomerID,
                customerName = customer.CustomerName,
                customerTier = customer.CustomerTier,
                creditLimit,
                currentOpenBalance,
                availableCredit,
                isLimitExceeded,
                creditUsagePercent,
                openInvoicesCount = openInvoices.Count
            });
        }

        private static string NormalizeCustomerTier(string? tier)
        {
            if (!string.IsNullOrWhiteSpace(tier))
            {
                foreach (var valid in ValidCustomerTiers)
                {
                    if (valid.Equals(tier.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        return valid;
                    }
                }
            }
            return "Retail";
        }
    }
}