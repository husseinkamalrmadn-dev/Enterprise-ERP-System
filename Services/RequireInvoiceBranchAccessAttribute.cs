using EnterpriseERP.API.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseERP.API.Services
{
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false)]
    public sealed class RequireInvoiceBranchAccessAttribute : Attribute, IAsyncActionFilter, IOrderedFilter
    {
        public int Order => int.MinValue;

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
            var branchAccess = context.HttpContext.RequestServices.GetRequiredService<BranchAccessService>();
            var role = ErpRoles.ResolveRole(context.HttpContext);

            var requestedBranchId = ErpBranch.ResolveBranchId(
                context.HttpContext,
                int.TryParse(context.HttpContext.Request.Query["branchId"], out var queryBranchId) ? queryBranchId : null);
            if (requestedBranchId.HasValue &&
                !await branchAccess.CanAccessBranchAsync(context.HttpContext, requestedBranchId.Value))
            {
                context.Result = ForbiddenResult();
                return;
            }

            if (context.RouteData.Values.TryGetValue("id", out var rawId) &&
                int.TryParse(rawId?.ToString(), out var invoiceId) &&
                invoiceId > 0)
            {
                var invoice = await db.Invoices
                    .AsNoTracking()
                    .Where(candidate => candidate.InvoiceID == invoiceId)
                    .Select(candidate => new { candidate.BranchID })
                    .FirstOrDefaultAsync();

                if (invoice != null &&
                    ((!invoice.BranchID.HasValue && role != ErpRoles.Admin) ||
                     (invoice.BranchID.HasValue &&
                      !await branchAccess.CanAccessBranchAsync(context.HttpContext, invoice.BranchID.Value))))
                {
                    context.Result = ForbiddenResult();
                    return;
                }
            }

            await next();
        }

        private static IActionResult ForbiddenResult() =>
            new ObjectResult(new { code = "BRANCH_FORBIDDEN", message = "غير مصرح لك بالوصول إلى بيانات هذا الفرع." })
            {
                StatusCode = StatusCodes.Status403Forbidden
            };
    }
}
