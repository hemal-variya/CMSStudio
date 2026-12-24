using CMSStudio.Application.DTOs;
using CMSStudio.Application.Interfaces;
using CMSStudio.Domain.Common;
using CMSStudio.Domain.Entities.Security;
using CMSStudio.Domain.Enums;
using CMSStudio.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CMSStudio.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Policy = "perm:" + AppPermissions.UsersView)]
public class UsersController(
    UserManager<ApplicationUser> userManager,
    RoleManager<ApplicationRole> roleManager,
    IApplicationDbContext db,
    IAuditService audit) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var users = await userManager.Users.OrderByDescending(u => u.CreatedAt).ToListAsync(ct);
        var list = new List<UserListDto>();
        foreach (var u in users)
        {
            list.Add(new UserListDto
            {
                Id = u.Id,
                FullName = u.FullName,
                Email = u.Email ?? "",
                JobTitle = u.JobTitle,
                IsActive = u.IsActive,
                LastLoginAt = u.LastLoginAt,
                CreatedAt = u.CreatedAt,
                Roles = (await userManager.GetRolesAsync(u)).ToList()
            });
        }
        ViewBag.Roles = await roleManager.Roles.OrderBy(r => r.Name).Select(r => r.Name!).ToListAsync(ct);
        return View(list);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = "perm:" + AppPermissions.UsersManage)]
    public async Task<IActionResult> Create(string fullName, string email, string password, string? jobTitle, string roleName, CancellationToken ct)
    {
        var user = new ApplicationUser
        {
            UserName = email.Trim(),
            Email = email.Trim(),
            EmailConfirmed = true,
            FullName = fullName.Trim(),
            JobTitle = jobTitle?.Trim(),
            IsActive = true
        };
        var res = await userManager.CreateAsync(user, password);
        if (!res.Succeeded)
        {
            TempData["Error"] = string.Join(" ", res.Errors.Select(e => e.Description));
            return RedirectToAction(nameof(Index));
        }

        if (!string.IsNullOrWhiteSpace(roleName) && await roleManager.RoleExistsAsync(roleName))
            await userManager.AddToRoleAsync(user, roleName);

        await audit.LogAsync("UserCreated", "User", user.Id, new { user.Email, Role = roleName }, ct);
        TempData["Success"] = $"User '{user.Email}' created.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = "perm:" + AppPermissions.UsersManage)]
    public async Task<IActionResult> ToggleActive(string id, CancellationToken ct)
    {
        var user = await userManager.FindByIdAsync(id);
        if (user is null) return NotFound();
        user.IsActive = !user.IsActive;
        await userManager.UpdateAsync(user);
        await audit.LogAsync("UserStatusToggled", "User", user.Id, new { user.IsActive }, ct);
        TempData["Success"] = $"User {(user.IsActive ? "activated" : "deactivated")}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = "perm:" + AppPermissions.UsersManage)]
    public async Task<IActionResult> AssignRole(string id, string roleName, CancellationToken ct)
    {
        var user = await userManager.FindByIdAsync(id);
        if (user is null) return NotFound();
        var current = await userManager.GetRolesAsync(user);
        await userManager.RemoveFromRolesAsync(user, current);
        if (await roleManager.RoleExistsAsync(roleName))
            await userManager.AddToRoleAsync(user, roleName);
        await audit.LogAsync("UserRoleChanged", "User", user.Id, new { Role = roleName }, ct);
        TempData["Success"] = $"Role updated to {roleName}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet, Authorize(Policy = "perm:" + AppPermissions.RolesManage)]
    public async Task<IActionResult> Roles(string? roleId, CancellationToken ct)
    {
        var roles = await roleManager.Roles.OrderBy(r => r.Name).ToListAsync(ct);
        var selected = string.IsNullOrEmpty(roleId) ? roles.FirstOrDefault() : roles.FirstOrDefault(r => r.Id == roleId);
        var allPerms = await db.Permissions.AsNoTracking().OrderBy(p => p.Category).ThenBy(p => p.Code).ToListAsync(ct);
        var grantedIds = selected is null
            ? new HashSet<Guid>()
            : await db.RolePermissions.AsNoTracking().Where(rp => rp.RoleId == selected.Id).Select(rp => rp.PermissionId).ToHashSetAsync(ct);

        var modules = await db.DynamicModules.AsNoTracking().OrderBy(m => m.PluralName).ToListAsync(ct);
        var modPerms = selected is null
            ? []
            : await db.ModulePermissions.AsNoTracking().Where(mp => mp.RoleId == selected.Id).ToListAsync(ct);

        ViewBag.Roles = roles;
        ViewBag.SelectedRole = selected;
        ViewBag.AllPermissions = allPerms;
        ViewBag.GrantedIds = grantedIds;
        ViewBag.Modules = modules;
        ViewBag.ModulePermissions = modPerms;
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = "perm:" + AppPermissions.RolesManage)]
    public async Task<IActionResult> SaveRolePermissions(string roleId, List<Guid>? permissionIds, CancellationToken ct)
    {
        var existing = await db.RolePermissions.Where(rp => rp.RoleId == roleId).ToListAsync(ct);
        db.RolePermissions.RemoveRange(existing);
        foreach (var pid in (permissionIds ?? []).Distinct())
            db.RolePermissions.Add(new RolePermission { RoleId = roleId, PermissionId = pid });
        await db.SaveChangesAsync(ct);
        await audit.LogAsync("RolePermissionsUpdated", "Role", roleId, new { Count = permissionIds?.Count ?? 0 }, ct);
        TempData["Success"] = "Role permissions updated.";
        return RedirectToAction(nameof(Roles), new { roleId });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = "perm:" + AppPermissions.RolesManage)]
    public async Task<IActionResult> SaveModulePermission(
        string roleId, Guid moduleId, bool canView, bool canCreate, bool canEdit, bool canDelete, bool canExport, bool canImport, RecordAccessScope recordScope, CancellationToken ct)
    {
        var mp = await db.ModulePermissions.FirstOrDefaultAsync(x => x.RoleId == roleId && x.DynamicModuleId == moduleId, ct);
        if (mp is null)
        {
            mp = new ModulePermission { RoleId = roleId, DynamicModuleId = moduleId };
            db.ModulePermissions.Add(mp);
        }
        mp.CanView = canView;
        mp.CanCreate = canCreate;
        mp.CanEdit = canEdit;
        mp.CanDelete = canDelete;
        mp.CanExport = canExport;
        mp.CanImport = canImport;
        mp.RecordScope = recordScope;
        await db.SaveChangesAsync(ct);
        TempData["Success"] = "Module permission updated.";
        return RedirectToAction(nameof(Roles), new { roleId });
    }
}
