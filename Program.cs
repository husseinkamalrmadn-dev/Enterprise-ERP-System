using EnterpriseERP.API.Data;
using EnterpriseERP.API.Services;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using System.Threading.RateLimiting;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

// 1. Dependency Injection: Register AppDbContext with MS SQL Server
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' was not found in config.");

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(connectionString));
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ITenantContext, TenantContext>();
builder.Services.AddSingleton<IImportJobQueue, ImportJobQueue>();
builder.Services.AddHostedService<ImportJobWorker>();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddProblemDetails();
builder.Services.AddResponseCompression(options => options.EnableForHttps = true);
builder.Services.AddRateLimiter(options =>
{
    options.AddPolicy("tenant-registration", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 5,
                Window = TimeSpan.FromMinutes(10),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
});

// 1.1 Register Enterprise Core Accounting, Auth & Business Services
builder.Services.AddScoped<IAccountingService, AccountingService>();
builder.Services.AddScoped<BranchAccessService>();
builder.Services.AddScoped<PricingMatrixService>();
builder.Services.AddScoped<RolePermissionService>();
builder.Services.AddScoped<RolePermissionAuthorizationFilter>();
builder.Services.AddSingleton<AuthTokenService>();
builder.Services.AddScoped<IPasswordHasher<AppUser>, PasswordHasher<AppUser>>();

// 2. Add Controllers with JSON serialization resilience
builder.Services.AddControllers()
    .AddMvcOptions(options => options.Filters.AddService<RolePermissionAuthorizationFilter>())
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNameCaseInsensitive = true;
        options.JsonSerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles;
    });

// 3. Configure Enterprise Permissive CORS Policy for Local, Vercel & Public DevTunnels
const string EnterpriseCorsPolicy = "EnterpriseCorsPolicy";

builder.Services.AddCors(options =>
{
    options.AddPolicy(EnterpriseCorsPolicy, policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader()
              .WithExposedHeaders("X-Demo-Branch-ID", "X-Demo-Warehouse-ID");
    });
});

// 4. Register Swagger Services
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

// 5. Configure Middleware Pipeline
app.UseForwardedHeaders(new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
});

app.UseExceptionHandler();
app.UseResponseCompression();

// Static Files support for wwwroot/index.html
app.UseDefaultFiles();
app.UseStaticFiles();

app.UseRouting();
app.UseRateLimiter();

// Enable Permissive CORS (placed between UseRouting and UseAuthorization / MapControllers)
app.UseCors(EnterpriseCorsPolicy);

// Enable Swagger UI in both Development and Production at /swagger
app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "Enterprise ERP API v1");
    c.RoutePrefix = "swagger";
});

// Liveness / Readiness Health Check Endpoint
app.MapGet("/health", () => Results.Ok(new
{
    status = "Healthy",
    timestamp = DateTime.UtcNow,
    environment = app.Environment.EnvironmentName,
    framework = ".NET 9 / .NET 10 Web API",
    system = "Enterprise ERP Core Engine",
    database = "MS SQL Server (SQLEXPRESS)"
})).AllowAnonymous();

app.MapGet("/api-docs", () => Results.Redirect("/swagger")).AllowAnonymous();

// Bearer Token Session Middleware (validates HMAC-SHA256 session tokens from /api/auth/login)
// and enforces authentication for every /api endpoint except the login endpoint itself.
app.Use(async (context, next) =>
{
    var authHeader = context.Request.Headers.Authorization.FirstOrDefault();
    if (!string.IsNullOrWhiteSpace(authHeader) && authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
    {
        var token = authHeader["Bearer ".Length..].Trim();
        var tokenService = context.RequestServices.GetRequiredService<AuthTokenService>();
        var principal = tokenService.ValidateToken(token);
        if (principal != null)
        {
            context.User = principal;
            var userId = ErpRoles.ResolveUserId(context);
            if (userId.HasValue)
            {
                var db = context.RequestServices.GetRequiredService<AppDbContext>();
                var user = await db.AppUsers
                    .AsNoTracking()
                    .FirstOrDefaultAsync(candidate => candidate.Id == userId.Value);
                if (user == null || !user.IsActive ||
                    !string.Equals(ErpRoles.Normalize(user.Role), ErpRoles.ResolveRole(context), StringComparison.OrdinalIgnoreCase))
                {
                    context.User = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity());
                }
                else
                {
                    var tenantIsAvailable = await db.Tenants.AsNoTracking()
                        .AnyAsync(tenant => tenant.TenantId == user.TenantId &&
                                            tenant.Status != "Suspended" &&
                                            tenant.Status != "Disabled" &&
                                            !(tenant.Status == "Trial" && tenant.TrialEndsAt.HasValue && tenant.TrialEndsAt.Value <= DateTime.UtcNow));
                    if (!tenantIsAvailable)
                        context.User = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity());
                }
            }
        }
    }

    var isApiRequest = context.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase);
    var isAnonymousEndpoint = context.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() != null;
    var isPreflight = HttpMethods.IsOptions(context.Request.Method);

    if (isApiRequest && !isAnonymousEndpoint && !isPreflight &&
        context.User?.Identity?.IsAuthenticated != true)
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        await context.Response.WriteAsJsonAsync(new
        {
            code = "AUTH_REQUIRED",
            message = "Authentication is required or the session has expired. Please sign in again."
        });
        return;
    }

    await next();
});

app.UseAuthorization();

app.MapControllers().RequireCors(EnterpriseCorsPolicy);

// 6. Database Auto-Migration and Seeding Scope
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    try
    {
        var context = services.GetRequiredService<AppDbContext>();
        await context.Database.MigrateAsync();
        var tenantContext = services.GetRequiredService<ITenantContext>();
        if (app.Environment.IsDevelopment())
        {
            tenantContext.SetTenantId(1);
            await DbSeeder.SeedAsync(context);
            context.ChangeTracker.Clear();
            tenantContext.SetTenantId(3);
            await DbSeeder.SeedAsync(context);
            context.ChangeTracker.Clear();
        }
        await PlatformAdminSeeder.SeedFromEnvironmentAsync(
            context,
            tenantContext,
            services.GetRequiredService<IPasswordHasher<AppUser>>());
    }
    catch (Exception ex)
    {
        var logger = services.GetRequiredService<ILogger<Program>>();
        logger.LogCritical(ex, "Database migration or tenant provisioning failed; application startup cannot continue.");
        throw;
    }
}

app.Run();
