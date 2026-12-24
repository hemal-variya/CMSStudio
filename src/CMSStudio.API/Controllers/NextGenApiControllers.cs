using System.Security.Claims;
using CMSStudio.Application.DTOs;
using CMSStudio.Application.Interfaces;
using CMSStudio.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace CMSStudio.API.Controllers;

[ApiController]
[Route("api/v1/templates")]
[Authorize(Policy = "perm:" + AppPermissions.TemplatesView)]
[EnableRateLimiting("api")]
public class TemplatesApiController(ITemplateService templates) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<ApiResponse<List<TemplateListItemDto>>>> GetAll([FromQuery] string? q, [FromQuery] string? category, CancellationToken ct) =>
        Ok(new ApiResponse<List<TemplateListItemDto>>(true, await templates.GetTemplatesAsync(q, category, ct)));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<TemplateDetailDto>>> Get(Guid id, CancellationToken ct)
    {
        var t = await templates.GetTemplateByIdAsync(id, ct);
        return t is null ? NotFound() : Ok(new ApiResponse<TemplateDetailDto>(true, t));
    }

    [HttpPost("import")]
    [Authorize(Policy = "perm:" + AppPermissions.TemplatesManage)]
    public async Task<ActionResult<ApiResponse<TemplateDetailDto>>> Import([FromBody] string manifestJson, CancellationToken ct)
    {
        var res = await templates.ImportTemplateAsync(manifestJson, isSystem: false, ct);
        return res.Succeeded
            ? CreatedAtAction(nameof(Get), new { id = res.Value!.Id }, new ApiResponse<TemplateDetailDto>(true, res.Value))
            : BadRequest(new ApiResponse<TemplateDetailDto>(false, null, res.Error, res.Errors));
    }

    [HttpPost("{id:guid}/install")]
    [Authorize(Policy = "perm:" + AppPermissions.TemplatesManage)]
    public async Task<ActionResult<ApiResponse<bool>>> Install(Guid id, CancellationToken ct)
    {
        var res = await templates.InstallTemplateAsync(id, ct);
        return res.Succeeded ? Ok(new ApiResponse<bool>(true, true)) : BadRequest(new ApiResponse<bool>(false, false, res.Error));
    }

    [HttpPost("{id:guid}/uninstall")]
    [Authorize(Policy = "perm:" + AppPermissions.TemplatesManage)]
    public async Task<ActionResult<ApiResponse<bool>>> Uninstall(Guid id, CancellationToken ct)
    {
        var res = await templates.UninstallTemplateAsync(id, ct);
        return res.Succeeded ? Ok(new ApiResponse<bool>(true, true)) : BadRequest(new ApiResponse<bool>(false, false, res.Error));
    }
}

[ApiController]
[Route("api/v1/dashboards")]
[Authorize(Policy = "perm:" + AppPermissions.DashboardsView)]
[EnableRateLimiting("api")]
public class DashboardsApiController(IDashboardBuilderService dashboards) : ControllerBase
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
    private IReadOnlyList<string> Roles => User.FindAll(ClaimTypes.Role).Select(c => c.Value).ToList();

    [HttpGet]
    public async Task<ActionResult<ApiResponse<List<UserDashboardDto>>>> GetAll(CancellationToken ct) =>
        Ok(new ApiResponse<List<UserDashboardDto>>(true, await dashboards.GetAccessibleDashboardsAsync(UserId, Roles, ct)));

    [HttpGet("{id:guid}/render")]
    public async Task<ActionResult<ApiResponse<List<RenderedDashboardWidgetDto>>>> Render(Guid id, [FromQuery] int days = 30, CancellationToken ct = default) =>
        Ok(new ApiResponse<List<RenderedDashboardWidgetDto>>(true, await dashboards.RenderWidgetsAsync(id, days, UserId, Roles, ct)));

    [HttpPost]
    [Authorize(Policy = "perm:" + AppPermissions.DashboardsManage)]
    public async Task<ActionResult<ApiResponse<UserDashboardDto>>> Save([FromBody] UserDashboardDto dto, CancellationToken ct)
    {
        var res = await dashboards.SaveDashboardAsync(dto, UserId, User.Identity?.Name, Roles, ct);
        return res.Succeeded ? Ok(new ApiResponse<UserDashboardDto>(true, res.Value)) : BadRequest(new ApiResponse<UserDashboardDto>(false, null, res.Error));
    }
}
