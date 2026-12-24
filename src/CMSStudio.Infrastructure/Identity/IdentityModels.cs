using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using CMSStudio.Application.DTOs;
using CMSStudio.Application.Interfaces;
using CMSStudio.Domain.Common;
using CMSStudio.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace CMSStudio.Infrastructure.Identity;

public class ApplicationUser : IdentityUser, ITenantEntity
{
    public Guid TenantId { get; set; } = AuditableEntity.DefaultTenantId;
    public string FullName { get; set; } = string.Empty;
    public string? JobTitle { get; set; }
    public string? AvatarUrl { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? LastLoginAt { get; set; }
}

public class ApplicationRole : IdentityRole
{
    public string? Description { get; set; }
    public bool IsSystem { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class PermissionRequirement(string permission) : IAuthorizationRequirement
{
    public string Permission { get; } = permission;
}

public sealed class PermissionPolicyProvider(IOptions<AuthorizationOptions> options)
    : DefaultAuthorizationPolicyProvider(options)
{
    public const string PolicyPrefix = "perm:";

    public override async Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        if (policyName.StartsWith(PolicyPrefix, StringComparison.OrdinalIgnoreCase))
        {
            var permission = policyName[PolicyPrefix.Length..];
            var policy = new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .AddRequirements(new PermissionRequirement(permission))
                .Build();
            return policy;
        }

        return await base.GetPolicyAsync(policyName);
    }
}

public sealed class PermissionAuthorizationHandler(IPermissionService permissionService)
    : AuthorizationHandler<PermissionRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        PermissionRequirement requirement)
    {
        if (context.User.Identity?.IsAuthenticated != true)
            return;

        if (context.User.IsInRole(AppRoles.SuperAdmin))
        {
            context.Succeed(requirement);
            return;
        }

        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
            return;

        if (await permissionService.HasPermissionAsync(userId, requirement.Permission))
            context.Succeed(requirement);
    }
}

public sealed class PermissionService(
    IApplicationDbContext db,
    UserManager<ApplicationUser> userManager) : IPermissionService
{
    public async Task<bool> HasPermissionAsync(string userId, string permissionCode, CancellationToken ct = default)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user is null || !user.IsActive)
            return false;

        var roles = await userManager.GetRolesAsync(user);
        if (roles.Contains(AppRoles.SuperAdmin))
            return true;

        var perms = await GetUserPermissionsAsync(userId, ct);
        return perms.Contains(permissionCode);
    }

    public async Task<HashSet<string>> GetUserPermissionsAsync(string userId, CancellationToken ct = default)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user is null || !user.IsActive)
            return [];

        var roleNames = await userManager.GetRolesAsync(user);
        if (roleNames.Contains(AppRoles.SuperAdmin))
        {
            return (await db.Permissions.Select(p => p.Code).ToListAsync(ct))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
        }

        var roleIds = await db.Permissions.AsNoTracking().AnyAsync(ct)
            ? await GetRoleIdsAsync(roleNames, ct)
            : [];

        var granted = (await db.RolePermissions
                .AsNoTracking()
                .Where(rp => roleIds.Contains(rp.RoleId))
                .Select(rp => rp.Permission.Code)
                .ToListAsync(ct))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var userOverrides = await db.UserPermissions
            .AsNoTracking()
            .Where(up => up.UserId == userId)
            .Select(up => new { up.Permission.Code, up.IsGranted })
            .ToListAsync(ct);

        foreach (var ov in userOverrides)
        {
            if (ov.IsGranted) granted.Add(ov.Code);
            else granted.Remove(ov.Code);
        }

        return granted;
    }

    public async Task<bool> CanAccessModuleAsync(string userId, Guid moduleId, string action, CancellationToken ct = default)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user is null || !user.IsActive)
            return false;

        var roleNames = await userManager.GetRolesAsync(user);
        if (roleNames.Contains(AppRoles.SuperAdmin) || roleNames.Contains(AppRoles.Administrator))
            return true;

        var roleIds = await GetRoleIdsAsync(roleNames, ct);
        var modulePerms = await db.ModulePermissions
            .AsNoTracking()
            .Where(mp => mp.DynamicModuleId == moduleId && roleIds.Contains(mp.RoleId))
            .ToListAsync(ct);

        if (modulePerms.Count > 0)
        {
            return action.ToLowerInvariant() switch
            {
                "view" => modulePerms.Any(m => m.CanView),
                "create" => modulePerms.Any(m => m.CanCreate),
                "edit" => modulePerms.Any(m => m.CanEdit),
                "delete" => modulePerms.Any(m => m.CanDelete),
                "export" => modulePerms.Any(m => m.CanExport),
                "import" => modulePerms.Any(m => m.CanImport),
                _ => false
            };
        }

        var fallbackCode = action.ToLowerInvariant() switch
        {
            "view" => AppPermissions.RecordsView,
            "create" => AppPermissions.RecordsCreate,
            "edit" => AppPermissions.RecordsEdit,
            "delete" => AppPermissions.RecordsDelete,
            "export" => AppPermissions.RecordsExport,
            "import" => AppPermissions.RecordsImport,
            _ => AppPermissions.RecordsView
        };

        return await HasPermissionAsync(userId, fallbackCode, ct);
    }

    public async Task<RecordAccessScope> GetRecordScopeAsync(string userId, Guid moduleId, CancellationToken ct = default)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user is null || !user.IsActive)
            return RecordAccessScope.None;

        var roleNames = await userManager.GetRolesAsync(user);
        if (roleNames.Contains(AppRoles.SuperAdmin) || roleNames.Contains(AppRoles.Administrator))
            return RecordAccessScope.All;

        var roleIds = await GetRoleIdsAsync(roleNames, ct);
        var scopes = await db.ModulePermissions
            .AsNoTracking()
            .Where(mp => mp.DynamicModuleId == moduleId && roleIds.Contains(mp.RoleId) && mp.CanView)
            .Select(mp => mp.RecordScope)
            .ToListAsync(ct);

        if (scopes.Count == 0)
            return await CanAccessModuleAsync(userId, moduleId, "view", ct) ? RecordAccessScope.All : RecordAccessScope.None;

        if (scopes.Contains(RecordAccessScope.All)) return RecordAccessScope.All;
        if (scopes.Contains(RecordAccessScope.Own)) return RecordAccessScope.Own;
        return RecordAccessScope.None;
    }

    private async Task<List<string>> GetRoleIdsAsync(IList<string> roleNames, CancellationToken ct)
    {
        if (db is DbContext ctx)
        {
            return await ctx.Set<ApplicationRole>()
                .AsNoTracking()
                .Where(r => r.Name != null && roleNames.Contains(r.Name))
                .Select(r => r.Id)
                .ToListAsync(ct);
        }
        return [];
    }
}

public sealed class JwtTokenService(IConfiguration configuration) : IJwtTokenService
{
    public Task<AuthTokenResponse> CreateTokenAsync(
        string userId,
        string email,
        string fullName,
        IList<string> roles,
        CancellationToken ct = default)
    {
        var keyText = configuration["Jwt:SecretKey"]
            ?? throw new InvalidOperationException("Jwt:SecretKey must be configured.");
        if (keyText.Length < 32)
            throw new InvalidOperationException("Jwt:SecretKey must be at least 32 characters.");

        var issuer = configuration["Jwt:Issuer"] ?? "CMSStudio";
        var audience = configuration["Jwt:Audience"] ?? "CMSStudio.API";
        var minutes = int.TryParse(configuration["Jwt:ExpiryMinutes"], out var m) ? m : 120;

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, userId),
            new(ClaimTypes.NameIdentifier, userId),
            new(JwtRegisteredClaimNames.Email, email),
            new(ClaimTypes.Email, email),
            new(ClaimTypes.Name, fullName),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        foreach (var role in roles)
            claims.Add(new Claim(ClaimTypes.Role, role));

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(keyText));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var expiresAt = DateTimeOffset.UtcNow.AddMinutes(minutes);

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            expires: expiresAt.UtcDateTime,
            signingCredentials: creds);

        var jwt = new JwtSecurityTokenHandler().WriteToken(token);
        return Task.FromResult(new AuthTokenResponse(jwt, expiresAt, userId, email, fullName, roles.ToList()));
    }
}
