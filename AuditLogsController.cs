using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using EnterpriseERP.API.Data;
using EnterpriseERP.API.Services;

namespace EnterpriseERP.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [RequireRole(ErpRoles.Admin, ErpRoles.Accountant)]
    public class AuditLogsController : ControllerBase
    {
        private readonly AppDbContext _context;

        public AuditLogsController(AppDbContext context)
        {
            _context = context;
        }

        // 1. GET: api/AuditLogs
        [HttpGet]
        public async Task<IActionResult> GetAuditLogs(
            [FromQuery] DateTime? startDate = null,
            [FromQuery] DateTime? endDate = null,
            [FromQuery] string? action = null,
            [FromQuery] string? entityName = null,
            [FromQuery] string? search = null,
            [FromQuery] int limit = 200,
            CancellationToken cancellationToken = default)
        {
            var planGate = await EnsureAuditLogsIncludedAsync(cancellationToken);
            if (planGate != null) return planGate;

            var query = _context.AuditLogs.AsNoTracking().AsQueryable();

            if (startDate.HasValue)
            {
                query = query.Where(l => l.Timestamp >= startDate.Value);
            }

            if (endDate.HasValue)
            {
                var eod = endDate.Value.Date.AddDays(1).AddTicks(-1);
                query = query.Where(l => l.Timestamp <= eod);
            }

            if (!string.IsNullOrWhiteSpace(action))
            {
                var a = action.Trim().ToUpperInvariant();
                query = query.Where(l => l.Action.ToUpper() == a);
            }

            if (!string.IsNullOrWhiteSpace(entityName))
            {
                var e = entityName.Trim().ToLower();
                query = query.Where(l => l.EntityName.ToLower() == e);
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                var s = search.Trim().ToLower();
                query = query.Where(l =>
                    (l.Details != null && l.Details.ToLower().Contains(s)) ||
                    l.PerformedBy.ToLower().Contains(s) ||
                    l.EntityID.ToLower().Contains(s) ||
                    l.Action.ToLower().Contains(s) ||
                    l.EntityName.ToLower().Contains(s));
            }

            if (limit <= 0 || limit > 1000)
            {
                limit = 200;
            }

            return Ok(await query.OrderByDescending(l => l.Timestamp).Take(limit).ToListAsync(cancellationToken));
        }

        // 2. GET: api/AuditLogs/Stats
        [HttpGet("Stats")]
        public async Task<IActionResult> GetAuditStats(CancellationToken cancellationToken = default)
        {
            var planGate = await EnsureAuditLogsIncludedAsync(cancellationToken);
            if (planGate != null) return planGate;

            var totalCount = await _context.AuditLogs.CountAsync(cancellationToken);
            var today = DateTime.Today;
            var todayCount = await _context.AuditLogs.CountAsync(l => l.Timestamp >= today, cancellationToken);

            var actionsBreakdown = await _context.AuditLogs
                .GroupBy(l => l.Action)
                .Select(g => new { Action = g.Key, Count = g.Count() })
                .ToListAsync();

            return Ok(new
            {
                totalCount,
                todayCount,
                actionsBreakdown
            });
        }

        // 3. GET: api/AuditLogs/Entity/Invoice/5
        [HttpGet("Entity/{entityName}/{entityId}")]
        public async Task<IActionResult> GetEntityAuditHistory(string entityName, string entityId, CancellationToken cancellationToken = default)
        {
            var planGate = await EnsureAuditLogsIncludedAsync(cancellationToken);
            if (planGate != null) return planGate;

            if (string.IsNullOrWhiteSpace(entityName) || string.IsNullOrWhiteSpace(entityId))
            {
                return BadRequest(new { message = "Entity name and ID are required." });
            }

            var e = entityName.Trim().ToLower();
            var id = entityId.Trim();

            return Ok(await _context.AuditLogs
                .AsNoTracking()
                .Where(l => l.EntityName.ToLower() == e && l.EntityID == id)
                .OrderByDescending(l => l.Timestamp)
                .ToListAsync(cancellationToken));
        }

        private async Task<IActionResult?> EnsureAuditLogsIncludedAsync(CancellationToken cancellationToken)
        {
            var included = await _context.Tenants.AsNoTracking()
                .Where(tenant => tenant.TenantId == _context.TenantScopeId)
                .Select(tenant => tenant.SubscriptionPlan!.IncludesAuditLogs)
                .FirstOrDefaultAsync(cancellationToken);
            if (!included)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    code = "PLAN_FEATURE_UNAVAILABLE",
                    message = "Audit logs are not included in the current workspace plan."
                });
            }
            return null;
        }
    }
}
