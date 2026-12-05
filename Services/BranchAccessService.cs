using EnterpriseERP.API.Data;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseERP.API.Services
{
    public sealed class BranchAccessService
    {
        private readonly AppDbContext _context;

        public BranchAccessService(AppDbContext context)
        {
            _context = context;
        }

        public async Task<List<int>> GetAccessibleBranchIdsAsync(HttpContext httpContext)
        {
            if (ErpRoles.ResolveRole(httpContext) == ErpRoles.Admin)
            {
                return await _context.Branches
                    .AsNoTracking()
                    .Where(branch => branch.IsActive)
                    .Select(branch => branch.BranchID)
                    .ToListAsync();
            }

            var userId = ErpRoles.ResolveUserId(httpContext);
            if (!userId.HasValue)
            {
                return new List<int>();
            }

            return await _context.AppUserBranches
                .AsNoTracking()
                .Where(access => access.AppUserId == userId.Value && access.Branch.IsActive)
                .Select(access => access.BranchID)
                .ToListAsync();
        }

        public async Task<bool> CanAccessBranchAsync(HttpContext httpContext, int branchId)
        {
            if (branchId <= 0)
            {
                return false;
            }

            if (ErpRoles.ResolveRole(httpContext) == ErpRoles.Admin)
            {
                return await _context.Branches
                    .AsNoTracking()
                    .AnyAsync(branch => branch.BranchID == branchId);
            }

            var branchIsActive = await _context.Branches
                .AsNoTracking()
                .AnyAsync(branch => branch.BranchID == branchId && branch.IsActive);
            if (!branchIsActive)
            {
                return false;
            }

            var userId = ErpRoles.ResolveUserId(httpContext);
            return userId.HasValue && await _context.AppUserBranches
                .AsNoTracking()
                .AnyAsync(access => access.AppUserId == userId.Value && access.BranchID == branchId);
        }
    }
}
