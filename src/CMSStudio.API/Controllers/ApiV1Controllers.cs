using System.Security.Claims;
using CMSStudio.Application.Common;
using CMSStudio.Application.DTOs;
using CMSStudio.Application.Interfaces;
using CMSStudio.Domain.Common;
using CMSStudio.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace CMSStudio.API.Controllers;

public sealed record ApiResponse<T>(bool Success, T? Data, string? Error = null, IReadOnlyList<string>? Errors = null);
public sealed record LoginRequest(string Email, string Password);

[ApiController]
[Route("api/v1/auth")]
[EnableRateLimiting("api")]
public class AuthController(
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    IJwtTokenService jwt) : ControllerBase
{
    [HttpPost("token")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<AuthTokenResponse>>> Token([FromBody] LoginRequest request, CancellationToken ct)
    {
        var user = await userManager.FindByEmailAsync(request.Email.Trim());
        if (user is null || !user.IsActive)
            return Unauthorized(new ApiResponse<AuthTokenResponse>(false, null, "Invalid credentials."));

        var check = await signInManager.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
        if (!check.Succeeded)
            return Unauthorized(new ApiResponse<AuthTokenResponse>(false, null, check.IsLockedOut ? "Account locked." : "Invalid credentials."));

        var roles = await userManager.GetRolesAsync(user);
        var token = await jwt.CreateTokenAsync(user.Id, user.Email!, user.FullName, roles, ct);
        return Ok(new ApiResponse<AuthTokenResponse>(true, token));
    }
}

[ApiController]
[Route("api/v1/modules")]
[Authorize]
[EnableRateLimiting("api")]
public class ModulesController(
    IDynamicModuleService modules,
    IDynamicRecordService records,
    IPermissionService permissions) : ControllerBase
{
    private string? UserId => User.FindFirstValue(ClaimTypes.NameIdentifier);

    [HttpGet]
    public async Task<ActionResult<ApiResponse<List<DynamicModuleListItemDto>>>> GetAll([FromQuery] bool publishedOnly = true, CancellationToken ct = default)
    {
        var list = await modules.GetModulesAsync(publishedOnly, ct);
        return Ok(new ApiResponse<List<DynamicModuleListItemDto>>(true, list));
    }

    [HttpGet("{slugOrId}")]
    public async Task<ActionResult<ApiResponse<DynamicModuleDetailDto>>> Get(string slugOrId, CancellationToken ct)
    {
        var mod = Guid.TryParse(slugOrId, out var id)
            ? await modules.GetModuleByIdAsync(id, ct)
            : await modules.GetModuleBySlugAsync(slugOrId, ct);
        return mod is null
            ? NotFound(new ApiResponse<DynamicModuleDetailDto>(false, null, "Module not found."))
            : Ok(new ApiResponse<DynamicModuleDetailDto>(true, mod));
    }

    [HttpPost]
    [Authorize(Policy = "perm:" + AppPermissions.ModulesCreate)]
    public async Task<ActionResult<ApiResponse<DynamicModuleDetailDto>>> Create([FromBody] DynamicModuleSaveRequest request, CancellationToken ct)
    {
        request.Id = null;
        var res = await modules.SaveModuleAsync(request, ct);
        return res.Succeeded
            ? CreatedAtAction(nameof(Get), new { slugOrId = res.Value!.Slug }, new ApiResponse<DynamicModuleDetailDto>(true, res.Value))
            : BadRequest(new ApiResponse<DynamicModuleDetailDto>(false, null, res.Error, res.Errors));
    }

    [HttpGet("{slug}/records")]
    public async Task<ActionResult<ApiResponse<PagedResult<DynamicRecordDto>>>> GetRecords(
        string slug, [FromQuery] string? q, [FromQuery] string? sortBy, [FromQuery] string sortDir = "desc",
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        var mod = await modules.GetModuleBySlugAsync(slug, ct);
        if (mod is null) return NotFound(new ApiResponse<PagedResult<DynamicRecordDto>>(false, null, "Module not found."));
        if (UserId is null || !await permissions.CanAccessModuleAsync(UserId, mod.Id, "view", ct)) return Forbid();

        var data = await records.GetRecordsAsync(slug, new QueryOptions { Search = q, SortBy = sortBy, SortDirection = sortDir, Page = page, PageSize = pageSize }, UserId, ct);
        return Ok(new ApiResponse<PagedResult<DynamicRecordDto>>(true, data));
    }

    [HttpGet("{slug}/records/{id:guid}")]
    public async Task<ActionResult<ApiResponse<DynamicRecordDto>>> GetRecord(string slug, Guid id, CancellationToken ct)
    {
        var mod = await modules.GetModuleBySlugAsync(slug, ct);
        if (mod is null) return NotFound();
        if (UserId is null || !await permissions.CanAccessModuleAsync(UserId, mod.Id, "view", ct)) return Forbid();

        var rec = await records.GetRecordByIdAsync(slug, id, ct);
        return rec is null ? NotFound() : Ok(new ApiResponse<DynamicRecordDto>(true, rec));
    }

    [HttpPost("{slug}/records")]
    public async Task<ActionResult<ApiResponse<DynamicRecordDto>>> CreateRecord(string slug, [FromBody] Dictionary<string, string?> values, CancellationToken ct)
    {
        var mod = await modules.GetModuleBySlugAsync(slug, ct);
        if (mod is null) return NotFound();
        if (UserId is null || !await permissions.CanAccessModuleAsync(UserId, mod.Id, "create", ct)) return Forbid();

        var res = await records.CreateRecordAsync(slug, values, UserId, ct);
        return res.Succeeded
            ? CreatedAtAction(nameof(GetRecord), new { slug, id = res.Value!.Id }, new ApiResponse<DynamicRecordDto>(true, res.Value))
            : BadRequest(new ApiResponse<DynamicRecordDto>(false, null, res.Error, res.Errors));
    }

    [HttpPut("{slug}/records/{id:guid}")]
    public async Task<ActionResult<ApiResponse<DynamicRecordDto>>> UpdateRecord(string slug, Guid id, [FromBody] Dictionary<string, string?> values, CancellationToken ct)
    {
        var mod = await modules.GetModuleBySlugAsync(slug, ct);
        if (mod is null) return NotFound();
        if (UserId is null || !await permissions.CanAccessModuleAsync(UserId, mod.Id, "edit", ct)) return Forbid();

        var res = await records.UpdateRecordAsync(slug, id, values, ct);
        return res.Succeeded
            ? Ok(new ApiResponse<DynamicRecordDto>(true, res.Value))
            : BadRequest(new ApiResponse<DynamicRecordDto>(false, null, res.Error, res.Errors));
    }

    [HttpDelete("{slug}/records/{id:guid}")]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteRecord(string slug, Guid id, CancellationToken ct)
    {
        var mod = await modules.GetModuleBySlugAsync(slug, ct);
        if (mod is null) return NotFound();
        if (UserId is null || !await permissions.CanAccessModuleAsync(UserId, mod.Id, "delete", ct)) return Forbid();

        var res = await records.DeleteRecordAsync(slug, id, ct);
        return res.Succeeded ? Ok(new ApiResponse<bool>(true, true)) : NotFound(new ApiResponse<bool>(false, false, res.Error));
    }
}

[ApiController]
[Route("api/v1/pages")]
[EnableRateLimiting("api")]
public class PagesApiController(ICmsService cms) : ControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<PagedResult<PageDto>>>> GetPublished([FromQuery] string? q, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        var result = await cms.GetPagesAsync(new QueryOptions { Search = q, Page = page, PageSize = pageSize }, publishedOnly: true, ct: ct);
        return Ok(new ApiResponse<PagedResult<PageDto>>(true, result));
    }

    [HttpGet("{slug}")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<PageDto>>> GetBySlug(string slug, CancellationToken ct)
    {
        var page = await cms.GetPublishedPageBySlugAsync(slug, ct);
        return page is null ? NotFound() : Ok(new ApiResponse<PageDto>(true, page));
    }
}

[ApiController]
[Route("api/v1/posts")]
[EnableRateLimiting("api")]
public class PostsApiController(ICmsService cms) : ControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<PagedResult<PostDto>>>> GetPublished([FromQuery] string? q, [FromQuery] string? category, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        var result = await cms.GetPostsAsync(new QueryOptions { Search = q, Page = page, PageSize = pageSize }, publishedOnly: true, categorySlug: category, ct: ct);
        return Ok(new ApiResponse<PagedResult<PostDto>>(true, result));
    }
}

[ApiController]
[Route("api/v1/media")]
[Authorize(Policy = "perm:" + AppPermissions.MediaView)]
public class MediaApiController(ICmsService cms) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<MediaFileDto>>>> Get([FromQuery] string? q, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) =>
        Ok(new ApiResponse<PagedResult<MediaFileDto>>(true, await cms.GetMediaFilesAsync(new QueryOptions { Search = q, Page = page, PageSize = pageSize }, ct: ct)));
}

[ApiController]
[Route("api/v1/forms")]
[EnableRateLimiting("api")]
public class FormsApiController(IFormService forms) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = "perm:" + AppPermissions.FormsView)]
    public async Task<ActionResult<ApiResponse<List<FormDefinitionDto>>>> GetAll(CancellationToken ct) =>
        Ok(new ApiResponse<List<FormDefinitionDto>>(true, await forms.GetFormsAsync(ct)));

    [HttpPost("{slug}/submit")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<Guid>>> Submit(string slug, [FromBody] Dictionary<string, string?> values, CancellationToken ct)
    {
        var res = await forms.SubmitFormAsync(slug, values, HttpContext.Connection.RemoteIpAddress?.ToString(), Request.Headers.UserAgent.ToString(), null, ct);
        return res.Succeeded
            ? Ok(new ApiResponse<Guid>(true, res.Value))
            : BadRequest(new ApiResponse<Guid>(false, Guid.Empty, res.Error, res.Errors));
    }
}

[ApiController]
[Route("api/v1/audit")]
[Authorize(Policy = "perm:" + AppPermissions.AuditView)]
public class AuditApiController(IApplicationDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<ApiResponse<List<AuditLogDto>>>> GetRecent([FromQuery] int take = 50, CancellationToken ct = default)
    {
        var logs = await db.AuditLogs.AsNoTracking()
            .OrderByDescending(a => a.Timestamp)
            .Take(Math.Clamp(take, 1, 200))
            .Select(a => new AuditLogDto(a.Id, a.UserName, a.Action, a.EntityName, a.EntityId, a.ChangesJson, a.IpAddress, a.Timestamp))
            .ToListAsync(ct);
        return Ok(new ApiResponse<List<AuditLogDto>>(true, logs));
    }
}
