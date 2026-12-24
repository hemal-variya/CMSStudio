using System.Security.Claims;
using CMSStudio.Application.DTOs;
using CMSStudio.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace CMSStudio.Web.ViewComponents;

public sealed class SidebarModulesViewComponent(IDynamicModuleService modules) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        var userId = HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
        var items = string.IsNullOrEmpty(userId)
            ? []
            : await modules.GetSidebarModulesForUserAsync(userId);
        return View(items);
    }
}

public sealed class PublicMenuViewComponent(ICmsService cms) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync(string code = "header")
    {
        var menu = await cms.GetMenuByCodeAsync(code, enabledOnly: true);
        return View(menu ?? new MenuDto { Code = code });
    }
}

public sealed class AdminNotificationsViewComponent(INotificationService notifications) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        var userId = HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
            return View((0, new List<NotificationDto>()));

        var count = await notifications.GetUnreadCountAsync(userId);
        var recent = await notifications.GetRecentAsync(userId, 6);
        return View((count, recent));
    }
}
