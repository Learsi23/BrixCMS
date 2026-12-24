using System.Security.Claims;
using BrixCMS.Open.Data;
using BrixCMS.Open.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

namespace BrixCMS.Open.Extensions.Authorization;

/// <summary>
/// Re-validates the admin auth cookie against the database on every request. A cookie stops
/// working as soon as its AdminUser row is deleted or its SecurityStamp rotates (password change,
/// 2FA change, recovery reset). The principal is rebuilt from the current row, so role and
/// permission edits apply on the next request instead of at the next login.
/// </summary>
public sealed class AdminCookieEvents : CookieAuthenticationEvents
{
    private readonly BrixDbContext _db;

    public AdminCookieEvents(BrixDbContext db) => _db = db;

    public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
    {
        var principal = context.Principal;
        var stamp = principal?.FindFirst(AdminAuthService.SecurityStampClaim)?.Value;

        AdminUser? admin = null;
        if (!string.IsNullOrEmpty(stamp) &&
            int.TryParse(principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id))
        {
            admin = await _db.AdminUsers.AsNoTracking()
                .FirstOrDefaultAsync(u => u.Id == id, context.HttpContext.RequestAborted);
        }

        if (admin is null || !string.Equals(admin.SecurityStamp, stamp, StringComparison.Ordinal))
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return;
        }

        context.ReplacePrincipal(AdminAuthService.BuildPrincipal(admin));
    }

    public override Task RedirectToLogin(RedirectContext<CookieAuthenticationOptions> context) =>
        IsApiOrAjax(context.Request) ? WriteStatus(context, StatusCodes.Status401Unauthorized) : base.RedirectToLogin(context);

    public override Task RedirectToAccessDenied(RedirectContext<CookieAuthenticationOptions> context) =>
        IsApiOrAjax(context.Request) ? WriteStatus(context, StatusCodes.Status403Forbidden) : base.RedirectToAccessDenied(context);

    private static bool IsApiOrAjax(HttpRequest request) =>
        request.Path.StartsWithSegments("/api") ||
        string.Equals(request.Headers["X-Requested-With"], "XMLHttpRequest", StringComparison.OrdinalIgnoreCase);

    private static Task WriteStatus(RedirectContext<CookieAuthenticationOptions> context, int status)
    {
        context.Response.StatusCode = status;
        return Task.CompletedTask;
    }
}
