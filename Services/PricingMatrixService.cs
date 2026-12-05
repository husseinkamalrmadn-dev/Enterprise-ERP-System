using EnterpriseERP.API.Data;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseERP.API.Services
{
    public sealed class PricingMatrixService
    {
        private readonly AppDbContext _context;

        public PricingMatrixService(AppDbContext context)
        {
            _context = context;
        }

        public async Task<Dictionary<(int ProductID, string PriceTier), decimal>> GetEffectivePricesAsync(
            IEnumerable<int> productIds,
            int? customerId,
            int? branchId,
            string? targetCurrencyCode = "KWD",
            decimal? targetExchangeRate = null)
        {
            var ids = productIds.Distinct().ToArray();
            if (ids.Length == 0)
            {
                return new Dictionary<(int ProductID, string PriceTier), decimal>();
            }

            var query = _context.ProductPrices
                .AsNoTracking()
                .Where(price => price.IsActive && ids.Contains(price.ProductID));

            if (customerId.HasValue)
            {
                query = query.Where(price => price.CustomerID == null || price.CustomerID == customerId.Value);
            }
            else
            {
                query = query.Where(price => price.CustomerID == null);
            }

            if (branchId.HasValue)
            {
                query = query.Where(price => price.BranchID == null || price.BranchID == branchId.Value);
            }
            else
            {
                query = query.Where(price => price.BranchID == null);
            }

            var candidates = await query.ToListAsync();
            var targetCurrency = PricingEngine.ResolveCurrency(targetCurrencyCode, targetExchangeRate);
            if (!targetCurrency.IsValid)
            {
                throw new InvalidOperationException(targetCurrency.ErrorMessage);
            }

            return candidates
                .GroupBy(price => (price.ProductID, Tier: price.PriceTier.Trim().ToUpperInvariant()))
                .ToDictionary(
                    group => (group.Key.ProductID, group.Key.Tier),
                    group =>
                    {
                        var selected = group
                        .OrderByDescending(price =>
                            (price.CustomerID.HasValue ? 2 : 0) +
                            (price.BranchID.HasValue ? 1 : 0))
                        .First();
                        var sourceRate = PricingEngine.DefaultExchangeRatesToKwd[selected.CurrencyCode];
                        return Math.Round(
                            selected.UnitPrice * sourceRate / targetCurrency.ExchangeRate,
                            3,
                            MidpointRounding.AwayFromZero);
                    });
        }
    }
}
