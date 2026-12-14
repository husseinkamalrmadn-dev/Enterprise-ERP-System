using EnterpriseERP.API.Data;

namespace EnterpriseERP.API.Services
{
    public static class PricingEngine
    {
        public static readonly Dictionary<string, decimal> DefaultExchangeRatesToKwd = new(StringComparer.OrdinalIgnoreCase)
        {
            ["KWD"] = 1.000000m,
            ["SAR"] = 0.082000m,
            ["EGP"] = 0.006200m,
            ["USD"] = 0.307000m
        };

        public static readonly HashSet<string> ValidPriceTiers = new(StringComparer.OrdinalIgnoreCase)
        {
            "Retail", "Wholesale", "Special", "Custom"
        };

        public static (bool IsValid, string CurrencyCode, decimal ExchangeRate, string? ErrorMessage) ResolveCurrency(
            string? rawCurrencyCode,
            decimal? rawExchangeRate)
        {
            var code = string.IsNullOrWhiteSpace(rawCurrencyCode)
                ? "KWD"
                : rawCurrencyCode.Trim().ToUpperInvariant();

            if (!DefaultExchangeRatesToKwd.TryGetValue(code, out var defaultRate))
            {
                return (false, code, 1m, $"العملة '{code}' غير مدعومة. العملات المدعومة: KWD, SAR, EGP, USD.");
            }

            decimal rate;
            if (code == "KWD")
            {
                rate = rawExchangeRate.HasValue && rawExchangeRate.Value > 0m ? rawExchangeRate.Value : 1m;
            }
            else
            {
                rate = rawExchangeRate.HasValue && rawExchangeRate.Value > 0m ? rawExchangeRate.Value : defaultRate;
            }

            if (rate <= 0m)
            {
                return (false, code, 0m, "سعر الصرف يجب أن يكون أكبر من صفر.");
            }

            return (true, code, Math.Round(rate, 6, MidpointRounding.AwayFromZero), null);
        }

        public static string NormalizePriceTier(string? rawTier)
        {
            if (!string.IsNullOrWhiteSpace(rawTier))
            {
                foreach (var valid in ValidPriceTiers)
                {
                    if (valid.Equals(rawTier.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        return valid;
                    }
                }
            }
            return "Retail";
        }

        public static LinePriceResolution ResolveLinePrice(
            Product product,
            string? requestedTier,
            decimal requestedCustomPrice,
            string activeRole,
            bool allowMinPriceOverride = false,
            decimal? matrixPrice = null)
        {
            var tier = NormalizePriceTier(requestedTier);
            var isAdmin = string.Equals(activeRole, ErpRoles.Admin, StringComparison.OrdinalIgnoreCase);

            // Backward compatibility: if caller passed a custom unitPrice > 0 without specifying a tier,
            // check whether it matches Retail/UnitPrice; if different and no tier was explicitly passed, treat as Custom.
            if (string.IsNullOrWhiteSpace(requestedTier) && requestedCustomPrice > 0m)
            {
                var defaultRetail = product.RetailPrice ?? product.UnitPrice;
                if (requestedCustomPrice != defaultRetail)
                {
                    tier = "Custom";
                }
            }

            if (tier == "Custom" && !product.AllowCustomPrice && !isAdmin)
            {
                return new LinePriceResolution
                {
                    IsValid = false,
                    ErrorCode = "CUSTOM_PRICE_DISABLED",
                    ErrorMessage = $"الصنف '{product.ProductName}' لا يسمح بتعديل السعر يدوياً إلا بصلاحية مدير النظام (Admin)."
                };
            }

            decimal resolvedPrice = matrixPrice.HasValue &&
                                    (tier != "Custom" || requestedCustomPrice <= 0m)
                ? matrixPrice.Value
                : tier switch
            {
                "Wholesale" => product.WholesalePrice ?? product.RetailPrice ?? product.UnitPrice,
                "Special" => product.SpecialPrice ?? product.RetailPrice ?? product.UnitPrice,
                "Custom" => requestedCustomPrice > 0m ? requestedCustomPrice : (product.RetailPrice ?? product.UnitPrice),
                _ => product.RetailPrice ?? product.UnitPrice
            };

            resolvedPrice = Math.Round(Math.Max(0m, resolvedPrice), 3, MidpointRounding.AwayFromZero);

            if (product.MinAllowedPrice > 0m && resolvedPrice < product.MinAllowedPrice)
            {
                if (!isAdmin)
                {
                    return new LinePriceResolution
                    {
                        IsValid = false,
                        ErrorCode = "BELOW_MIN_PRICE",
                        ErrorMessage = $"السعر المحدد للصنف '{product.ProductName}' ({resolvedPrice:N3}) أقل من الحد الأدنى المسموح ({product.MinAllowedPrice:N3}). يتطلب موافقة مدير النظام (Admin).",
                        MinAllowedPrice = product.MinAllowedPrice,
                        AttemptedPrice = resolvedPrice
                    };
                }
                else if (allowMinPriceOverride == false && tier == "Custom")
                {
                    // Admin can override MinAllowedPrice directly or explicitly; allow Admin seamlessly.
                }
            }

            var unitCostAtSale = Math.Round(product.CostPrice, 3, MidpointRounding.AwayFromZero);

            return new LinePriceResolution
            {
                IsValid = true,
                PriceTierUsed = tier,
                UnitPrice = resolvedPrice,
                UnitCostAtSale = unitCostAtSale
            };
        }

        public static decimal CalculateLineProfit(decimal unitPrice, decimal unitCostAtSale, decimal quantity) =>
            Math.Round((unitPrice - unitCostAtSale) * quantity, 3, MidpointRounding.AwayFromZero);

        public static decimal ConvertToBaseKwd(decimal amount, decimal exchangeRate) =>
            Math.Round(amount * (exchangeRate > 0m ? exchangeRate : 1m), 3, MidpointRounding.AwayFromZero);
    }

    public sealed class LinePriceResolution
    {
        public bool IsValid { get; set; }
        public string? ErrorCode { get; set; }
        public string? ErrorMessage { get; set; }
        public string PriceTierUsed { get; set; } = "Retail";
        public decimal UnitPrice { get; set; }
        public decimal UnitCostAtSale { get; set; }
        public decimal MinAllowedPrice { get; set; }
        public decimal AttemptedPrice { get; set; }
    }
}
