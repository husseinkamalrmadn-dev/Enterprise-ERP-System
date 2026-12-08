using System.ComponentModel.DataAnnotations;
using EnterpriseERP.API.Data;
using EnterpriseERP.API.Services;
using Microsoft.AspNetCore.Mvc;

namespace EnterpriseERP.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public sealed class RolePermissionsController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly RolePermissionService _permissions;

        public RolePermissionsController(AppDbContext context, RolePermissionService permissions)
        {
            _context = context;
            _permissions = permissions;
        }

        [HttpGet]
        public async Task<ActionResult<IReadOnlyList<RolePermissionMatrixRow>>> GetMatrix(CancellationToken cancellationToken)
        {
            var role = ErpRoles.ResolveRole(HttpContext);
            return Ok(await _permissions.GetMatrixAsync(
                role == ErpRoles.Admin ? null : role,
                cancellationToken));
        }

        [HttpPut]
        public async Task<IActionResult> UpdateMatrix(
            [FromBody] UpdateRolePermissionMatrixRequest request,
            CancellationToken cancellationToken)
        {
            if (ErpRoles.ResolveRole(HttpContext) != ErpRoles.Admin)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { message = "إدارة مصفوفة الصلاحيات متاحة لمدير النظام فقط." });
            }

            if (request.Permissions == null || request.Permissions.Count > 500)
            {
                return BadRequest(new { message = "قائمة الصلاحيات مطلوبة ويجب ألا تتجاوز 500 صلاحية." });
            }

            var updates = new List<RolePermissionUpdate>();
            foreach (var row in request.Permissions)
            {
                if (row == null || !ErpRoles.All.Contains(row.Role) ||
                    !RolePermissionService.IsValidModule(row.Module) ||
                    !RolePermissionService.IsValidAction(row.Action))
                {
                    return BadRequest(new { message = "تحتوي القائمة على دور أو وحدة أو إجراء غير صالح." });
                }

                if (row.Role.Equals(ErpRoles.Admin, StringComparison.OrdinalIgnoreCase))
                {
                    return BadRequest(new { message = "صلاحيات مدير النظام ثابتة ولا يمكن تعديلها من المصفوفة." });
                }

                updates.Add(new RolePermissionUpdate(
                    ErpRoles.Normalize(row.Role),
                    row.Module,
                    row.Action,
                    row.IsAllowed));
            }

            if (updates.Select(row => $"{row.Role}|{row.Module}|{row.Action}")
                .Distinct(StringComparer.OrdinalIgnoreCase).Count() != updates.Count)
            {
                return BadRequest(new { message = "توجد صلاحية مكررة في القائمة." });
            }

            await _permissions.SaveMatrixAsync(
                updates,
                ErpRoles.ResolveActorName(HttpContext),
                cancellationToken);

            await AuditHelper.LogAsync(
                _context,
                "UPDATE",
                "RolePermission",
                "matrix",
                $"تم تحديث مصفوفة صلاحيات الأدوار ({updates.Count} بنداً).",
                ErpRoles.ResolveActorName(HttpContext));

            return Ok(await _permissions.GetMatrixAsync(cancellationToken: cancellationToken));
        }
    }

    public sealed class UpdateRolePermissionMatrixRequest
    {
        [Required]
        public List<UpdateRolePermissionItem> Permissions { get; set; } = new();
    }

    public sealed class UpdateRolePermissionItem
    {
        [Required]
        public string Role { get; set; } = string.Empty;

        [Required]
        public string Module { get; set; } = string.Empty;

        [Required]
        public string Action { get; set; } = string.Empty;

        public bool IsAllowed { get; set; }
    }
}
