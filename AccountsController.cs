using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using EnterpriseERP.API.Data;
using EnterpriseERP.API.Services;

namespace EnterpriseERP.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AccountsController : ControllerBase
    {
        private static readonly HashSet<string> ValidAccountTypes = new(StringComparer.OrdinalIgnoreCase)
        {
            "Asset", "Liability", "Equity", "Revenue", "Expense"
        };

        private static readonly HashSet<string> ValidNormalBalances = new(StringComparer.OrdinalIgnoreCase)
        {
            "Debit", "Credit"
        };

        private readonly AppDbContext _context;

        public AccountsController(AppDbContext context)
        {
            _context = context;
        }

        // 1. GET: api/Accounts (supports flat or hierarchical tree via ?hierarchy=true)
        [HttpGet]
        public async Task<ActionResult<IEnumerable<Account>>> GetAccounts(
            [FromQuery] bool hierarchy = false,
            [FromQuery] string? type = null,
            [FromQuery] string? search = null,
            [FromQuery] bool? postingOnly = null,
            [FromQuery] bool? isActive = null)
        {
            var query = _context.Accounts.AsNoTracking().AsQueryable();

            if (!string.IsNullOrWhiteSpace(type))
            {
                var t = type.Trim().ToLower();
                query = query.Where(a => a.AccountType.ToLower() == t);
            }

            if (postingOnly.HasValue)
            {
                query = query.Where(a => a.IsPostingAllowed == postingOnly.Value);
            }

            if (isActive.HasValue)
            {
                query = query.Where(a => a.IsActive == isActive.Value);
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                var s = search.Trim().ToLower();
                query = query.Where(a =>
                    a.AccountCode.ToLower().Contains(s) ||
                    a.AccountNameAr.ToLower().Contains(s) ||
                    a.AccountNameEn.ToLower().Contains(s));
            }

            var accounts = await query.OrderBy(a => a.AccountCode).ToListAsync();

            if (hierarchy)
            {
                return Ok(BuildAccountTree(accounts));
            }

            return Ok(accounts);
        }

        // 1b. GET: api/Accounts/tree
        [HttpGet("tree")]
        public async Task<ActionResult<IEnumerable<Account>>> GetAccountsTree(
            [FromQuery] string? type = null,
            [FromQuery] bool? isActive = null)
        {
            var query = _context.Accounts.AsNoTracking().AsQueryable();

            if (!string.IsNullOrWhiteSpace(type))
            {
                var t = type.Trim().ToLower();
                query = query.Where(a => a.AccountType.ToLower() == t);
            }

            if (isActive.HasValue)
            {
                query = query.Where(a => a.IsActive == isActive.Value);
            }

            var accounts = await query.OrderBy(a => a.AccountCode).ToListAsync();
            return Ok(BuildAccountTree(accounts));
        }

        // 2. GET: api/Accounts/5
        [HttpGet("{id:int}")]
        public async Task<ActionResult<Account>> GetAccount(int id)
        {
            if (id <= 0)
            {
                return BadRequest(new { message = "معرّف الحساب غير صالح." });
            }

            var account = await _context.Accounts
                .AsNoTracking()
                .Include(a => a.ParentAccount)
                .Include(a => a.SubAccounts)
                .FirstOrDefaultAsync(a => a.AccountID == id);

            if (account == null)
            {
                return NotFound(new { message = $"الحساب المحاسبي #{id} غير موجود." });
            }

            return Ok(account);
        }

        // 3. POST: api/Accounts
        [HttpPost]
        [RequireRole(ErpRoles.Admin, ErpRoles.Accountant)]
        public async Task<ActionResult<Account>> PostAccount([FromBody] AccountUpsertDto dto)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            var accountCode = dto.AccountCode?.Trim() ?? string.Empty;
            var nameAr = (dto.AccountNameAr ?? dto.NameAr)?.Trim() ?? string.Empty;
            var nameEn = (dto.AccountNameEn ?? dto.NameEn)?.Trim() ?? string.Empty;

            if (string.IsNullOrWhiteSpace(accountCode))
            {
                return BadRequest(new { message = "رمز/كود الحساب مطلوب إجبارياً." });
            }

            if (string.IsNullOrWhiteSpace(nameAr))
            {
                return BadRequest(new { message = "اسم الحساب بالعربية مطلوب." });
            }

            if (!TryNormalizeEnum(dto.AccountType, ValidAccountTypes, out var accountType))
            {
                return BadRequest(new { message = "نوع الحساب غير صالح. القيم المسموحة: Asset, Liability, Equity, Revenue, Expense." });
            }

            if (!TryNormalizeEnum(dto.NormalBalance, ValidNormalBalances, out var normalBalance))
            {
                return BadRequest(new { message = "طبيعة الحساب غير صالحة. القيم المسموحة: Debit, Credit." });
            }

            var codeExists = await _context.Accounts.AnyAsync(a => a.AccountCode == accountCode);
            if (codeExists)
            {
                return BadRequest(new { message = $"كود الحساب '{accountCode}' مسجل مسبقاً لحساب آخر." });
            }

            int? parentId = null;
            if (dto.ParentAccountId.HasValue && dto.ParentAccountId.Value > 0)
            {
                var parentExists = await _context.Accounts.AnyAsync(a => a.AccountID == dto.ParentAccountId.Value);
                if (!parentExists)
                {
                    return BadRequest(new { message = "الحساب الرئيسي المحدد غير موجود." });
                }
                parentId = dto.ParentAccountId.Value;
            }

            var account = new Account
            {
                AccountCode = accountCode,
                AccountNameAr = nameAr,
                AccountNameEn = nameEn,
                AccountType = accountType,
                NormalBalance = normalBalance,
                ParentAccountId = parentId,
                IsPostingAllowed = dto.IsPostingAllowed,
                IsActive = dto.IsActive,
                CreatedAt = DateTime.Now
            };

            _context.Accounts.Add(account);
            await _context.SaveChangesAsync();

            await AuditHelper.LogAsync(
                _context,
                "CREATE",
                "Account",
                account.AccountID.ToString(),
                $"تم إنشاء حساب جديد بدليل الحسابات: ({account.AccountCode}) {account.AccountNameAr} [{account.AccountType}]"
            );

            return CreatedAtAction(nameof(GetAccount), new { id = account.AccountID }, account);
        }

        // 4. PUT: api/Accounts/5
        [HttpPut("{id:int}")]
        [RequireRole(ErpRoles.Admin, ErpRoles.Accountant)]
        public async Task<IActionResult> PutAccount(int id, [FromBody] AccountUpsertDto dto)
        {
            if (id <= 0)
            {
                return BadRequest(new { message = "معرّف الحساب غير صالح." });
            }

            var existing = await _context.Accounts.FindAsync(id);
            if (existing == null)
            {
                return NotFound(new { message = $"الحساب المحاسبي #{id} غير موجود." });
            }

            var accountCode = dto.AccountCode?.Trim() ?? string.Empty;
            var nameAr = (dto.AccountNameAr ?? dto.NameAr)?.Trim() ?? string.Empty;
            var nameEn = (dto.AccountNameEn ?? dto.NameEn)?.Trim() ?? string.Empty;

            if (string.IsNullOrWhiteSpace(accountCode))
            {
                return BadRequest(new { message = "رمز/كود الحساب مطلوب إجبارياً." });
            }

            if (string.IsNullOrWhiteSpace(nameAr))
            {
                return BadRequest(new { message = "اسم الحساب بالعربية مطلوب." });
            }

            if (!TryNormalizeEnum(dto.AccountType, ValidAccountTypes, out var accountType))
            {
                return BadRequest(new { message = "نوع الحساب غير صالح. القيم المسموحة: Asset, Liability, Equity, Revenue, Expense." });
            }

            if (!TryNormalizeEnum(dto.NormalBalance, ValidNormalBalances, out var normalBalance))
            {
                return BadRequest(new { message = "طبيعة الحساب غير صالحة. القيم المسموحة: Debit, Credit." });
            }

            var codeConflict = await _context.Accounts.AnyAsync(a => a.AccountCode == accountCode && a.AccountID != id);
            if (codeConflict)
            {
                return BadRequest(new { message = $"كود الحساب '{accountCode}' مستخدم لحساب آخر." });
            }

            int? parentId = null;
            if (dto.ParentAccountId.HasValue && dto.ParentAccountId.Value > 0)
            {
                if (dto.ParentAccountId.Value == id)
                {
                    return BadRequest(new { message = "لا يمكن تعيين الحساب كأصل لنفسه." });
                }

                var parentExists = await _context.Accounts.AnyAsync(a => a.AccountID == dto.ParentAccountId.Value);
                if (!parentExists)
                {
                    return BadRequest(new { message = "الحساب الرئيسي المحدد غير موجود." });
                }

                if (await WouldCreateCycleAsync(id, dto.ParentAccountId.Value))
                {
                    return BadRequest(new { message = "لا يمكن ربط الحساب بأحد حساباته الفرعية (تداخل دائري في الشجرة)." });
                }

                parentId = dto.ParentAccountId.Value;
            }

            existing.AccountCode = accountCode;
            existing.AccountNameAr = nameAr;
            existing.AccountNameEn = nameEn;
            existing.AccountType = accountType;
            existing.NormalBalance = normalBalance;
            existing.ParentAccountId = parentId;
            existing.IsPostingAllowed = dto.IsPostingAllowed;
            existing.IsActive = dto.IsActive;

            await _context.SaveChangesAsync();

            await AuditHelper.LogAsync(
                _context,
                "UPDATE",
                "Account",
                id.ToString(),
                $"تم تعديل الحساب المحاسبي ({existing.AccountCode}) {existing.AccountNameAr}"
            );

            return NoContent();
        }

        // 5. PATCH: api/Accounts/5/toggle-active
        [HttpPatch("{id:int}/toggle-active")]
        [RequireRole(ErpRoles.Admin, ErpRoles.Accountant)]
        public async Task<IActionResult> ToggleAccountActive(int id)
        {
            if (id <= 0)
            {
                return BadRequest(new { message = "معرّف الحساب غير صالح." });
            }

            var account = await _context.Accounts.FindAsync(id);
            if (account == null)
            {
                return NotFound(new { message = $"الحساب المحاسبي #{id} غير موجود." });
            }

            account.IsActive = !account.IsActive;
            await _context.SaveChangesAsync();

            var stateLabel = account.IsActive ? "تفعيل" : "تعطيل";
            await AuditHelper.LogAsync(
                _context,
                "UPDATE",
                "Account",
                id.ToString(),
                $"تم {stateLabel} الحساب المحاسبي ({account.AccountCode}) {account.AccountNameAr}"
            );

            return Ok(new
            {
                message = $"تم {stateLabel} الحساب بنجاح.",
                accountID = account.AccountID,
                accountCode = account.AccountCode,
                accountNameAr = account.AccountNameAr,
                isActive = account.IsActive
            });
        }

        // 6. DELETE: api/Accounts/5
        [HttpDelete("{id:int}")]
        [RequireRole(ErpRoles.Admin, ErpRoles.Accountant)]
        public async Task<IActionResult> DeleteAccount(int id)
        {
            if (id <= 0)
            {
                return BadRequest(new { message = "معرّف الحساب غير صالح." });
            }

            var account = await _context.Accounts.FindAsync(id);
            if (account == null)
            {
                return NotFound(new { message = $"الحساب المحاسبي #{id} غير موجود." });
            }

            var hasChildren = await _context.Accounts.AnyAsync(a => a.ParentAccountId == id);
            if (hasChildren)
            {
                return BadRequest(new { message = "لا يمكن حذف هذا الحساب لأنه يحتوي على حسابات فرعية تابعة له." });
            }

            var hasTransactions = await _context.JournalEntryLines.AnyAsync(l => l.AccountID == id);
            if (hasTransactions)
            {
                return BadRequest(new { message = "لا يمكن حذف هذا الحساب لوجود حركات وقيود محاسبية مسجلة عليه. يمكنك تعطيل الحساب بدلاً من حذفه." });
            }

            _context.Accounts.Remove(account);
            await _context.SaveChangesAsync();

            await AuditHelper.LogAsync(
                _context,
                "DELETE",
                "Account",
                id.ToString(),
                $"تم حذف الحساب المحاسبي: ({account.AccountCode}) {account.AccountNameAr}"
            );

            return NoContent();
        }

        private static List<Account> BuildAccountTree(List<Account> accounts)
        {
            var idSet = accounts.Select(a => a.AccountID).ToHashSet();
            var lookup = accounts.ToLookup(a => a.ParentAccountId);

            foreach (var acc in accounts)
            {
                acc.SubAccounts = lookup[acc.AccountID].ToList();
            }

            return accounts
                .Where(a => a.ParentAccountId == null || !idSet.Contains(a.ParentAccountId.Value))
                .ToList();
        }

        private async Task<bool> WouldCreateCycleAsync(int accountId, int proposedParentId)
        {
            var parentMap = await _context.Accounts
                .AsNoTracking()
                .ToDictionaryAsync(a => a.AccountID, a => a.ParentAccountId);

            var visited = new HashSet<int> { accountId };
            int? current = proposedParentId;

            while (current.HasValue)
            {
                if (!visited.Add(current.Value))
                {
                    return true;
                }
                current = parentMap.TryGetValue(current.Value, out var nextParent) ? nextParent : null;
            }

            return false;
        }

        private static bool TryNormalizeEnum(string? raw, HashSet<string> allowed, out string normalized)
        {
            normalized = string.Empty;
            if (string.IsNullOrWhiteSpace(raw))
            {
                return false;
            }

            var trimmed = raw.Trim();
            foreach (var item in allowed)
            {
                if (item.Equals(trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    normalized = item;
                    return true;
                }
            }
            return false;
        }
    }

    public class AccountUpsertDto
    {
        public int? AccountID { get; set; }
        public string AccountCode { get; set; } = string.Empty;
        public string? AccountNameAr { get; set; }
        public string? AccountNameEn { get; set; }
        public string? NameAr { get; set; }
        public string? NameEn { get; set; }
        public string AccountType { get; set; } = "Asset";
        public string NormalBalance { get; set; } = "Debit";
        public int? ParentAccountId { get; set; }
        public bool IsPostingAllowed { get; set; } = true;
        public bool IsActive { get; set; } = true;
    }
}
