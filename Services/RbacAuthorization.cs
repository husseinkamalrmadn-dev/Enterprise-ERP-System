using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using EnterpriseERP.API.Data;

namespace EnterpriseERP.API.Services
{
    public static class ErpRoles
    {
        public const string Admin = "Admin";
        public const string Accountant = "Accountant";
        public const string Sales = "Sales";
        public const string Warehouse = "Warehouse";
        public const string User = "User";
        public const string PlatformSuperAdmin = "PlatformSuperAdmin";

        public static readonly HashSet<string> All = new(StringComparer.OrdinalIgnoreCase)
        {
            Admin, Accountant, Sales, Warehouse, User
        };

        public static string Normalize(string? role)
        {
            if (string.Equals(role?.Trim(), PlatformSuperAdmin, StringComparison.OrdinalIgnoreCase))
                return PlatformSuperAdmin;

            if (!string.IsNullOrWhiteSpace(role))
            {
                foreach (var r in All)
                {
                    if (r.Equals(role.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        return r;
                    }
                }
            }
            return User;
        }

        public static bool IsPrivilegedMarginViewer(string? role) =>
            string.Equals(role, Admin, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(role, Accountant, StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Resolves the caller role exclusively from the authenticated Bearer token claims.
        /// Unauthenticated requests are treated as the least-privileged "User" role; they are
        /// rejected earlier by the global authentication middleware and by RequireRole.
        /// </summary>
        public static string ResolveRole(HttpContext? httpContext)
        {
            if (httpContext?.User?.Identity?.IsAuthenticated != true)
            {
                return User;
            }

            if (httpContext.User.IsInRole(PlatformSuperAdmin))
                return PlatformSuperAdmin;

            foreach (var role in All)
            {
                if (httpContext.User.IsInRole(role))
                {
                    return role;
                }
            }

            return User;
        }

        public static int? ResolveUserId(HttpContext? httpContext)
        {
            var idClaim = httpContext?.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return int.TryParse(idClaim, out var id) ? id : null;
        }

        public static string ResolveActorName(HttpContext? httpContext, string? explicitActor = null)
        {
            // The authenticated token identity always wins so audit trails cannot be spoofed
            // through request body/header values.
            if (httpContext?.User?.Identity?.IsAuthenticated == true)
            {
                var fullName = httpContext.User.FindFirst("fullName")?.Value;
                if (!string.IsNullOrWhiteSpace(fullName))
                {
                    return fullName;
                }
                if (!string.IsNullOrWhiteSpace(httpContext.User.Identity.Name))
                {
                    return httpContext.User.Identity.Name;
                }
            }

            if (!string.IsNullOrWhiteSpace(explicitActor))
            {
                return explicitActor.Trim();
            }

            return "System";
        }

        public static string ResolveUsername(HttpContext? httpContext)
        {
            if (httpContext?.User?.Identity?.IsAuthenticated == true)
            {
                return httpContext.User.Identity.Name ?? "system";
            }
            return "system";
        }
    }

    public static class ErpBranch
    {
        public const string HeaderName = "X-Branch-ID";

        /// <summary>
        /// Resolves an explicit branch query filter, otherwise the branch selected by the frontend.
        /// Returns null when no branch context is supplied (all branches).
        /// </summary>
        public static int? ResolveBranchId(HttpContext? httpContext, int? explicitBranchId = null)
        {
            if (explicitBranchId.HasValue && explicitBranchId.Value > 0)
            {
                return explicitBranchId.Value;
            }

            if (httpContext != null &&
                httpContext.Request.Headers.TryGetValue(HeaderName, out var values))
            {
                var raw = values.FirstOrDefault()?.Trim();
                if (int.TryParse(raw, out var id) && id > 0)
                {
                    return id;
                }
            }

            return null;
        }
    }

    public sealed class AuthTokenService
    {
        private readonly byte[] _secretKey;
        private static readonly TimeSpan TokenLifetime = TimeSpan.FromHours(12);

        public AuthTokenService(IConfiguration configuration)
        {
            var configuredKey = configuration["Auth:SigningKey"];
            if (string.IsNullOrWhiteSpace(configuredKey))
            {
                // Deterministic machine/app fallback key for local IIS/Kestrel sessions
                configuredKey = $"NewTrinaERP-KWD-{Environment.MachineName}-2026-SecretKey!";
            }
            _secretKey = SHA256.HashData(Encoding.UTF8.GetBytes(configuredKey));
        }

        public (string Token, DateTime ExpiresAt) CreateToken(AppUser user)
        {
            var expiresAt = DateTime.UtcNow.Add(TokenLifetime);
            var payloadObj = new TokenPayload
            {
                Uid = user.Id,
                Sub = user.Username,
                FullName = user.FullName,
                Role = ErpRoles.Normalize(user.Role),
                TenantId = user.TenantId,
                Exp = new DateTimeOffset(expiresAt).ToUnixTimeSeconds()
            };

            var headerJson = Base64UrlEncode(Encoding.UTF8.GetBytes("{\"alg\":\"HS256\",\"typ\":\"NTE\"}"));
            var payloadJson = Base64UrlEncode(JsonSerializer.SerializeToUtf8Bytes(payloadObj));
            var unsigned = $"{headerJson}.{payloadJson}";
            var signature = ComputeSignature(unsigned);

            return ($"{unsigned}.{signature}", expiresAt);
        }

        public ClaimsPrincipal? ValidateToken(string token)
        {
            if (string.IsNullOrWhiteSpace(token)) return null;

            var parts = token.Split('.');
            if (parts.Length != 3) return null;

            var unsigned = $"{parts[0]}.{parts[1]}";
            var expectedSig = ComputeSignature(unsigned);
            if (!CryptographicOperations.FixedTimeEquals(
                    Encoding.UTF8.GetBytes(parts[2]),
                    Encoding.UTF8.GetBytes(expectedSig)))
            {
                return null;
            }

            try
            {
                var payloadBytes = Base64UrlDecode(parts[1]);
                var payload = JsonSerializer.Deserialize<TokenPayload>(payloadBytes);
                if (payload == null) return null;

                var nowUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                if (payload.Exp <= nowUnix) return null;

                var claims = new List<Claim>
                {
                    new(ClaimTypes.NameIdentifier, payload.Uid.ToString()),
                    new(ClaimTypes.Name, payload.Sub),
                    new("fullName", payload.FullName),
                    new(ClaimTypes.Role, ErpRoles.Normalize(payload.Role)),
                    new("tenant_id", payload.TenantId.ToString())
                };

                var identity = new ClaimsIdentity(claims, "Bearer");
                return new ClaimsPrincipal(identity);
            }
            catch
            {
                return null;
            }
        }

        private string ComputeSignature(string input)
        {
            using var hmac = new HMACSHA256(_secretKey);
            var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(input));
            return Base64UrlEncode(hash);
        }

        private static string Base64UrlEncode(byte[] bytes) =>
            Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        private static byte[] Base64UrlDecode(string input)
        {
            var padded = input.Replace('-', '+').Replace('_', '/');
            switch (padded.Length % 4)
            {
                case 2: padded += "=="; break;
                case 3: padded += "="; break;
            }
            return Convert.FromBase64String(padded);
        }

        private sealed class TokenPayload
        {
            public int Uid { get; set; }
            public string Sub { get; set; } = string.Empty;
            public string FullName { get; set; } = string.Empty;
            public string Role { get; set; } = string.Empty;
            public int TenantId { get; set; }
            public long Exp { get; set; }
        }
    }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false)]
    public sealed class RequireRoleAttribute : Attribute, IAsyncActionFilter, IOrderedFilter
    {
        private readonly HashSet<string> _allowedRoles;

        public int Order => int.MinValue;
        public IReadOnlyCollection<string> AllowedRoles => _allowedRoles;

        public RequireRoleAttribute(params string[] roles)
        {
            _allowedRoles = new HashSet<string>(roles, StringComparer.OrdinalIgnoreCase);
        }

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            if (context.HttpContext.User?.Identity?.IsAuthenticated != true)
            {
                context.Result = new ObjectResult(new
                {
                    code = "AUTH_REQUIRED",
                    message = "يجب تسجيل الدخول أولاً للوصول إلى هذا الإجراء."
                })
                {
                    StatusCode = StatusCodes.Status401Unauthorized
                };
                return;
            }

            var role = ErpRoles.ResolveRole(context.HttpContext);
            var controller = context.RouteData.Values["controller"]?.ToString();
            var actionName = context.RouteData.Values["action"]?.ToString();
            var module = RolePermissionService.ResolveModule(controller);
            var permissionAction = RolePermissionService.ResolveAction(
                context.HttpContext.Request.Method,
                actionName);
            var defaultAllowed = _allowedRoles.Count == 0 || _allowedRoles.Contains(role);
            var platformSuperAdmin = role == ErpRoles.PlatformSuperAdmin;
            var allowed = platformSuperAdmin
                ? _allowedRoles.Contains(ErpRoles.PlatformSuperAdmin) && module == null
                : ErpRoles.All.Contains(role) && defaultAllowed;
            var adminOnly = _allowedRoles.Count == 1 && _allowedRoles.Contains(ErpRoles.Admin);

            if (adminOnly)
            {
                allowed = role == ErpRoles.Admin;
            }
            else if (module != null && role != ErpRoles.Admin && !platformSuperAdmin)
            {
                var permissions = context.HttpContext.RequestServices.GetRequiredService<RolePermissionService>();
                allowed = await permissions.IsAllowedAsync(
                    role,
                    module,
                    permissionAction,
                    defaultAllowed,
                    context.HttpContext.RequestAborted);
            }

            if (!allowed)
            {
                context.Result = new ObjectResult(new
                {
                    code = "FORBIDDEN_ROLE",
                    message = $"غير مصرح للدور '{role}' بتنفيذ الإجراء '{permissionAction}' في وحدة '{module ?? controller ?? "النظام"}'.",
                    activeRole = role,
                    module,
                    action = permissionAction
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
