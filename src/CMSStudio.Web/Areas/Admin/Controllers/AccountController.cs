using System.Net;
using System.Text;
using CMSStudio.Application.Interfaces;
using CMSStudio.Domain.Entities.Security;
using CMSStudio.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;

namespace CMSStudio.Web.Areas.Admin.Controllers;

[Area("Admin")]
public class AccountController(
    SignInManager<ApplicationUser> signInManager,
    UserManager<ApplicationUser> userManager,
    IApplicationDbContext db,
    IAuditService audit,
    IEmailService emailService) : Controller
{
    [HttpGet, AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction("Index", "Dashboard", new { area = "Admin" });
        ViewBag.ReturnUrl = returnUrl;
        return View();
    }

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken, EnableRateLimiting("auth")]
    public async Task<IActionResult> Login(string email, string password, bool rememberMe, string? returnUrl = null, CancellationToken ct = default)
    {
        ViewBag.ReturnUrl = returnUrl;
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            ViewBag.Error = "Email and password are required.";
            return View();
        }

        var user = await userManager.FindByEmailAsync(email.Trim());
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var ua = Request.Headers.UserAgent.ToString();

        if (user is null || !user.IsActive)
        {
            db.LoginHistories.Add(new LoginHistory { Email = email.Trim(), Succeeded = false, FailureReason = user is null ? "Unknown user" : "Inactive account", IpAddress = ip, UserAgent = ua });
            await db.SaveChangesAsync(ct);
            ViewBag.Error = "Invalid email or password.";
            return View();
        }

        var result = await signInManager.PasswordSignInAsync(user, password, rememberMe, lockoutOnFailure: true);
        if (result.Succeeded)
        {
            user.LastLoginAt = DateTimeOffset.UtcNow;
            await userManager.UpdateAsync(user);
            db.LoginHistories.Add(new LoginHistory { UserId = user.Id, Email = user.Email!, Succeeded = true, IpAddress = ip, UserAgent = ua });
            await db.SaveChangesAsync(ct);
            await audit.LogAsync("UserLogin", "User", user.Id, new { user.Email }, ct);

            if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
                return LocalRedirect(returnUrl);
            return RedirectToAction("Index", "Dashboard", new { area = "Admin" });
        }

        db.LoginHistories.Add(new LoginHistory { UserId = user.Id, Email = user.Email!, Succeeded = false, FailureReason = result.IsLockedOut ? "Locked out" : "Bad password", IpAddress = ip, UserAgent = ua });
        await db.SaveChangesAsync(ct);
        ViewBag.Error = result.IsLockedOut
            ? "Account locked due to multiple failed attempts. Try again in 15 minutes."
            : "Invalid email or password.";
        return View();
    }

    [HttpPost, Authorize, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await signInManager.SignOutAsync();
        return RedirectToAction(nameof(Login));
    }

    [HttpGet, AllowAnonymous]
    public IActionResult AccessDenied() => View();

    [HttpGet, AllowAnonymous]
    public IActionResult ForgotPassword() => View();

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken, EnableRateLimiting("auth")]
    public async Task<IActionResult> ForgotPassword(string email, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            ViewBag.Error = "Please enter your email address.";
            return View();
        }

        var user = await userManager.FindByEmailAsync(email.Trim());
        if (user is not null && user.IsActive)
        {
            var token = await userManager.GeneratePasswordResetTokenAsync(user);
            var encodedToken = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
            var resetUrl = Url.Action(
                nameof(ResetPassword),
                "Account",
                new { area = "Admin", email = user.Email, code = encodedToken },
                Request.Scheme);

            var html = $"""
                <h2>Reset Your CMS Studio Password</h2>
                <p>We received a request to reset the password for <strong>{WebUtility.HtmlEncode(user.Email!)}</strong>.</p>
                <p><a href="{WebUtility.HtmlEncode(resetUrl ?? "")}" style="display:inline-block;padding:10px 18px;background:#2563eb;color:#fff;text-decoration:none;border-radius:6px;">Reset Password</a></p>
                <p style="color:#64748b;font-size:12px;">If you did not request this, you can safely ignore this email.</p>
                """;

            await emailService.SendAsync(user.Email!, "Reset your CMS Studio password", html, ct);
            await audit.LogAsync("PasswordResetRequested", "User", user.Id, new { user.Email }, ct);
        }

        // Always show confirmation to prevent user enumeration
        return RedirectToAction(nameof(ForgotPasswordConfirmation));
    }

    [HttpGet, AllowAnonymous]
    public IActionResult ForgotPasswordConfirmation() => View();

    [HttpGet, AllowAnonymous]
    public IActionResult ResetPassword(string? email, string? code)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(code))
            return BadRequest("Invalid password reset link.");

        ViewBag.Email = email;
        ViewBag.Code = code;
        return View();
    }

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken, EnableRateLimiting("auth")]
    public async Task<IActionResult> ResetPassword(string email, string code, string password, string confirmPassword, CancellationToken ct)
    {
        ViewBag.Email = email;
        ViewBag.Code = code;

        if (password != confirmPassword)
        {
            ViewBag.Error = "Passwords do not match.";
            return View();
        }

        var user = await userManager.FindByEmailAsync(email.Trim());
        if (user is null)
        {
            TempData["Success"] = "Your password has been reset. You may now sign in.";
            return RedirectToAction(nameof(Login));
        }

        string decodedToken;
        try
        {
            decodedToken = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(code));
        }
        catch
        {
            ViewBag.Error = "Invalid or expired reset token.";
            return View();
        }

        var res = await userManager.ResetPasswordAsync(user, decodedToken, password);
        if (!res.Succeeded)
        {
            ViewBag.Error = string.Join(" ", res.Errors.Select(e => e.Description));
            return View();
        }

        await audit.LogAsync("PasswordResetCompleted", "User", user.Id, new { user.Email }, ct);
        TempData["Success"] = "Password reset successfully. Please sign in.";
        return RedirectToAction(nameof(Login));
    }

    [HttpGet, Authorize]
    public async Task<IActionResult> Profile()
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null) return RedirectToAction(nameof(Login));
        ViewBag.Roles = await userManager.GetRolesAsync(user);
        ViewBag.LoginHistory = await db.LoginHistories.AsNoTracking()
            .Where(l => l.UserId == user.Id)
            .OrderByDescending(l => l.AttemptedAt)
            .Take(10)
            .ToListAsync();
        return View(user);
    }

    [HttpPost, Authorize, ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(string currentPassword, string newPassword, string confirmPassword)
    {
        if (newPassword != confirmPassword)
        {
            TempData["Error"] = "New password and confirmation do not match.";
            return RedirectToAction(nameof(Profile));
        }

        var user = await userManager.GetUserAsync(User);
        if (user is null) return RedirectToAction(nameof(Login));

        var res = await userManager.ChangePasswordAsync(user, currentPassword, newPassword);
        if (res.Succeeded)
            TempData["Success"] = "Password updated successfully.";
        else
            TempData["Error"] = string.Join(" ", res.Errors.Select(e => e.Description));

        return RedirectToAction(nameof(Profile));
    }
}
