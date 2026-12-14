using System.Reflection;
using EnterpriseERP.API.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Routing;

namespace EnterpriseERP.API.Services
{
    public sealed record RolePermissionMatrixRow(
        string Role,
        string Module,
        string Action,
        bool IsAllowed,
        bool DefaultAllowed,
        bool IsOverride);

    public sealed record RolePermissionUpdate(string Role, string Module, string Action, bool IsAllowed);

    public sealed class RolePermissionService
    {
        private static readonly string[] Actions = ["View", "Create", "Edit", "Approve", "Delete"];
        private static readonly string[] Modules =
        [
            "Dashboard", "Finance", "Accounting", "Sales", "Inventory", "Warehouses",
            "Purchases", "HR", "Security", "Branches", "Customers", "Settings"
        ];
        private static readonly Dictionary<string, string> ControllerModules = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Dashboard"] = "Dashboard",
            ["Finance"] = "Finance",
            ["Accounts"] = "Accounting",
            ["Invoices"] = "Sales",
            ["SalesOrders"] = "Sales",
            ["SalesOrderItems"] = "Sales",
            ["Products"] = "Inventory",
            ["ProductStock"] = "Inventory",
            ["ProductPrices"] = "Inventory",
            ["StockMovements"] = "Inventory",
            ["Warehouses"] = "Warehouses",
            ["Suppliers"] = "Purchases",
            ["PurchaseOrders"] = "Purchases",
            ["Employees"] = "HR",
            ["Payroll"] = "HR",
            ["AuditLogs"] = "Security",
            ["TestData"] = "Security",
            ["Users"] = "Security",
            ["Settings"] = "Settings",
            ["Branches"] = "Branches",
            ["Customers"] = "Customers"
        };

        private readonly AppDbContext _context;

        public RolePermissionService(AppDbContext context) => _context = context;

        public static string? ResolveModule(string? controller) =>
            controller != null && ControllerModules.TryGetValue(controller, out var module) ? module : null;

        public static string ResolveAction(string? httpMethod, string? actionName)
        {
            var name = actionName ?? string.Empty;
            if (name.Contains("approve", StringComparison.OrdinalIgnoreCase) ||
                name.Contains("issue", StringComparison.OrdinalIgnoreCase) ||
                name.Contains("reverse", StringComparison.OrdinalIgnoreCase) ||
                name.Contains("post", StringComparison.OrdinalIgnoreCase) ||
                name.Contains("receive", StringComparison.OrdinalIgnoreCase))
            {
                return "Approve";
            }

            return httpMethod?.ToUpperInvariant() switch
            {
                "GET" => "View",
                "POST" => "Create",
                "PUT" or "PATCH" => "Edit",
                "DELETE" => "Delete",
                _ => "View"
            };
        }

        public async Task<bool> IsAllowedAsync(
            string role,
            string module,
            string action,
            bool defaultAllowed,
            CancellationToken cancellationToken = default)
        {
            if (string.Equals(role, ErpRoles.Admin, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            var configured = await _context.RolePermissions.AsNoTracking()
                .Where(permission =>
                    permission.Role == role &&
                    permission.Module == module &&
                    permission.Action == action)
                .Select(permission => (bool?)permission.IsAllowed)
                .FirstOrDefaultAsync(cancellationToken);

            return configured ?? defaultAllowed;
        }

        public async Task<IReadOnlyList<RolePermissionMatrixRow>> GetMatrixAsync(
            string? roleFilter = null,
            CancellationToken cancellationToken = default)
        {
            var overrides = await _context.RolePermissions.AsNoTracking()
                .ToDictionaryAsync(
                    permission => $"{permission.Role}|{permission.Module}|{permission.Action}",
                    permission => permission.IsAllowed,
                    cancellationToken);
            var defaults = GetDefaults();

            var rows = new List<RolePermissionMatrixRow>();
            foreach (var role in ErpRoles.All.Where(role =>
                         roleFilter == null || role.Equals(roleFilter, StringComparison.OrdinalIgnoreCase)))
            foreach (var module in Modules)
            foreach (var action in Actions)
            {
                var key = $"{role}|{module}|{action}";
                var defaultAllowed = defaults.TryGetValue(key, out var allowed) && allowed;
                var hasOverride = overrides.TryGetValue(key, out var overrideAllowed);
                rows.Add(new RolePermissionMatrixRow(
                    role,
                    module,
                    action,
                    hasOverride ? overrideAllowed : defaultAllowed,
                    defaultAllowed,
                    hasOverride));
            }

            return rows
                .OrderBy(row => row.Module)
                .ThenBy(row => Array.IndexOf(Actions, row.Action))
                .ThenBy(row => row.Role)
                .ToList();
        }

        public async Task SaveMatrixAsync(
            IReadOnlyCollection<RolePermissionUpdate> updates,
            string actor,
            CancellationToken cancellationToken = default)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
            foreach (var update in updates)
            {
                var existing = await _context.RolePermissions.FirstOrDefaultAsync(permission =>
                    permission.Role == update.Role &&
                    permission.Module == update.Module &&
                    permission.Action == update.Action, cancellationToken);

                if (update.IsAllowed == GetDefault(update.Role, update.Module, update.Action))
                {
                    if (existing != null) _context.RolePermissions.Remove(existing);
                    continue;
                }

                if (existing == null)
                {
                    existing = new RolePermission
                    {
                        Role = update.Role,
                        Module = update.Module,
                        Action = update.Action
                    };
                    _context.RolePermissions.Add(existing);
                }

                existing.IsAllowed = update.IsAllowed;
                existing.UpdatedAt = DateTime.UtcNow;
                existing.UpdatedBy = actor;
            }

            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        public static bool IsValidModule(string module) => Modules.Contains(module, StringComparer.Ordinal);
        public static bool IsValidAction(string action) => Actions.Contains(action, StringComparer.Ordinal);
        public static bool GetBaselineAllowed(string role, string module, string action) =>
            GetDefault(role, module, action);

        private static bool GetDefault(string role, string module, string action) =>
            GetDefaults().TryGetValue($"{role}|{module}|{action}", out var allowed) && allowed;

        private static Dictionary<string, bool> GetDefaults()
        {
            var result = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            var controllerTypes = typeof(RequireRoleAttribute).Assembly.GetTypes()
                .Where(type => !type.IsAbstract && typeof(ControllerBase).IsAssignableFrom(type));

            foreach (var controller in controllerTypes)
            {
                var controllerName = controller.Name.EndsWith("Controller", StringComparison.Ordinal)
                    ? controller.Name[..^"Controller".Length]
                    : controller.Name;
                var module = ResolveModule(controllerName);
                if (module == null) continue;

                var classRoleAttribute = controller.GetCustomAttribute<RequireRoleAttribute>();
                foreach (var method in controller.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly))
                {
                    var httpAttribute = method.GetCustomAttributes().OfType<HttpMethodAttribute>().FirstOrDefault();
                    if (httpAttribute == null) continue;
                    var methodRoles = method.GetCustomAttribute<RequireRoleAttribute>();
                    var methodName = ResolveAction(httpAttribute.HttpMethods.FirstOrDefault(), method.Name);
                    var roles = ResolveDefaultRoles(classRoleAttribute, methodRoles);
                    foreach (var role in ErpRoles.All)
                    {
                        var key = $"{role}|{module}|{methodName}";
                        result[key] = result.TryGetValue(key, out var previous)
                            ? previous || roles.Contains(role, StringComparer.OrdinalIgnoreCase)
                            : roles.Contains(role, StringComparer.OrdinalIgnoreCase);
                    }

                }
            }

            return result;
        }

        private static IReadOnlyCollection<string> ResolveDefaultRoles(
            RequireRoleAttribute? classRoles,
            RequireRoleAttribute? methodRoles)
        {
            var classAllowed = classRoles?.AllowedRoles;
            var methodAllowed = methodRoles?.AllowedRoles;
            if (classAllowed == null && methodAllowed == null) return ErpRoles.All;
            if (classAllowed == null) return methodAllowed!;
            if (methodAllowed == null) return classAllowed;
            return classAllowed.Intersect(methodAllowed, StringComparer.OrdinalIgnoreCase).ToArray();
        }
    }

    public sealed class RolePermissionAuthorizationFilter : IAsyncActionFilter, IOrderedFilter
    {
        private readonly RolePermissionService _permissions;

        public int Order => int.MinValue + 1;

        public RolePermissionAuthorizationFilter(RolePermissionService permissions) =>
            _permissions = permissions;

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            var controllerAction = context.ActionDescriptor as ControllerActionDescriptor;
            var module = RolePermissionService.ResolveModule(controllerAction?.ControllerName);
            if (module == null)
            {
                await next();
                return;
            }

            var role = ErpRoles.ResolveRole(context.HttpContext);
            var action = RolePermissionService.ResolveAction(
                context.HttpContext.Request.Method,
                controllerAction?.ActionName);
            var baselineAllowed = RolePermissionService.GetBaselineAllowed(role, module, action);
            var allowed = role == ErpRoles.Admin || await _permissions.IsAllowedAsync(
                role,
                module,
                action,
                defaultAllowed: baselineAllowed,
                cancellationToken: context.HttpContext.RequestAborted);

            if (!allowed)
            {
                context.Result = new ObjectResult(new
                {
                    code = "FORBIDDEN_PERMISSION",
                    message = $"غير مصرح للدور '{role}' بتنفيذ الإجراء '{action}' في وحدة '{module}'.",
                    activeRole = role,
                    module,
                    action
                })
                {
                    StatusCode = StatusCodes.Status403Forbidden
                };
                return;
            }

            await next();
        }
    }
}
