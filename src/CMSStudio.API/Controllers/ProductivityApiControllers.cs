using System.Security.Claims;
using CMSStudio.Application.DTOs;
using CMSStudio.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace CMSStudio.API.Controllers;

[ApiController]
[Route("api/v1/search")]
[Authorize]
[EnableRateLimiting("api")]
public class SearchApiController(IGlobalSearchService search) : ControllerBase
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
    private IReadOnlyList<string> Roles => User.FindAll(ClaimTypes.Role).Select(c => c.Value).ToList();

    [HttpGet]
    public async Task<ActionResult<ApiResponse<GlobalSearchResponseDto>>> Search([FromQuery] string q, [FromQuery] string? category, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) =>
        Ok(new ApiResponse<GlobalSearchResponseDto>(true, await search.SearchAsync(q, category, UserId, Roles, page, pageSize, true, ct)));

    [HttpGet("suggest")]
    public async Task<ActionResult<ApiResponse<List<GlobalSearchHitDto>>>> Suggest([FromQuery] string q, CancellationToken ct) =>
        Ok(new ApiResponse<List<GlobalSearchHitDto>>(true, await search.SuggestAsync(q, UserId, Roles, 8, ct)));
}

[ApiController]
[Route("api/v1/records/{slug}/{recordId:guid}/comments")]
[Authorize]
[EnableRateLimiting("api")]
public class CommentsApiController(
    IDynamicModuleService modules,
    IPermissionService permissions,
    ICommentService comments) : ControllerBase
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
    private IReadOnlyList<string> Roles => User.FindAll(ClaimTypes.Role).Select(c => c.Value).ToList();

    [HttpGet]
    public async Task<ActionResult<ApiResponse<List<RecordCommentDto>>>> Get(string slug, Guid recordId, CancellationToken ct)
    {
        var mod = await modules.GetModuleBySlugAsync(slug, ct);
        if (mod is null) return NotFound();
        if (!await permissions.CanAccessModuleAsync(UserId, mod.Id, "view", ct)) return Forbid();
        return Ok(new ApiResponse<List<RecordCommentDto>>(true, await comments.GetCommentsAsync(recordId, UserId, Roles, ct)));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<RecordCommentDto>>> Create(string slug, Guid recordId, [FromBody] string body, CancellationToken ct)
    {
        var mod = await modules.GetModuleBySlugAsync(slug, ct);
        if (mod is null) return NotFound();
        if (!await permissions.CanAccessModuleAsync(UserId, mod.Id, "view", ct)) return Forbid();
        var res = await comments.AddCommentAsync(slug, recordId, body, UserId, User.Identity?.Name ?? "user", ct);
        return res.Succeeded ? Ok(new ApiResponse<RecordCommentDto>(true, res.Value)) : BadRequest(new ApiResponse<RecordCommentDto>(false, null, res.Error));
    }
}
