using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using EnterpriseERP.API.Data;
using EnterpriseERP.API.Services;

namespace EnterpriseERP.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class SettingsController : ControllerBase
    {
        private readonly AppDbContext _context;

        public SettingsController(AppDbContext context)
        {
            _context = context;
        }

        // 1. GET: api/Settings
        [HttpGet]
        public async Task<ActionResult<SystemSetting>> GetSettings()
        {
            var setting = await _context.SystemSettings.FirstOrDefaultAsync();
            if (setting == null)
            {
                var tenant = _context.TenantScopeId.HasValue
                    ? await _context.Tenants.AsNoTracking()
                        .FirstOrDefaultAsync(item => item.TenantId == _context.TenantScopeId.Value)
                    : null;
                setting = new SystemSetting
                {
                    CompanyName = tenant?.Name ?? "Workspace",
                    CurrencySymbol = CurrencySymbolFor(tenant?.CurrencyCode ?? "KWD")
                };
                _context.SystemSettings.Add(setting);
                await _context.SaveChangesAsync();
            }

            return setting;
        }

        // 2. PUT: api/Settings
        [HttpPut]
        [HttpPost]
        [RequireRole(ErpRoles.Admin)]
        public async Task<ActionResult<SystemSetting>> UpdateSettings([FromBody] SystemSetting update)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            var setting = await _context.SystemSettings.FirstOrDefaultAsync();
            if (setting == null)
            {
                setting = new SystemSetting();
                _context.SystemSettings.Add(setting);
            }

            setting.CompanyName = string.IsNullOrWhiteSpace(update.CompanyName) ? setting.CompanyName : update.CompanyName.Trim();
            setting.CompanyLogoUrl = update.CompanyLogoUrl;
            setting.TaxNumber = update.TaxNumber;
            setting.CurrencySymbol = string.IsNullOrWhiteSpace(update.CurrencySymbol) ? "ج.م" : update.CurrencySymbol.Trim();
            setting.Phone = update.Phone;
            setting.Email = update.Email;
            setting.Address = update.Address;
            setting.CommercialRegister = update.CommercialRegister;

            if (_context.TenantScopeId.HasValue)
            {
                var tenant = await _context.Tenants.FirstOrDefaultAsync(
                    item => item.TenantId == _context.TenantScopeId.Value);
                if (tenant != null)
                {
                    tenant.Name = setting.CompanyName;
                    tenant.CurrencyCode = CurrencyCodeFor(setting.CurrencySymbol);
                    tenant.UpdatedAt = DateTime.UtcNow;
                }
            }

            await _context.SaveChangesAsync();

            await AuditHelper.LogAsync(
                _context,
                "UPDATE",
                "SystemSettings",
                setting.SettingID.ToString(),
                $"تم تحديث إعدادات وهوية المنشأة: {setting.CompanyName} (الرقم الضريبي: {setting.TaxNumber})"
            );

            return Ok(setting);
        }

        private static string CurrencySymbolFor(string code) => code.Trim().ToUpperInvariant() switch
        {
            "KWD" => "د.ك",
            "SAR" => "ر.س",
            "EGP" => "ج.م",
            "USD" => "USD",
            "EUR" => "EUR",
            _ => code.Trim().ToUpperInvariant()
        };

        private static string CurrencyCodeFor(string? symbol) => symbol?.Trim().ToUpperInvariant() switch
        {
            "د.ك" => "KWD",
            "ر.س" => "SAR",
            "ج.م" => "EGP",
            "USD" => "USD",
            "EUR" => "EUR",
            { Length: 3 } code when code.All(char.IsAsciiLetter) => code,
            _ => "KWD"
        };
    }
}
