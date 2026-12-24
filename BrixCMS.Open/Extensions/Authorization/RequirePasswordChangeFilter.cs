using BrixCMS.Open.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;

namespace BrixCMS.Open.Extensions.Authorization;

/// <summary>
/// Keeps an admin who still has to replace the default (or recovery) password on the Security page
/// until they do: every other Manager action redirects to /Manager/Admins (403 for AJAX calls).
/// The flag comes from AdminUser.MustChangePassword via the principal AdminCookieEvents rebuilds
/// on every request, so it clears the moment the password is changed.
/// </summary>
public sealed class RequirePasswordChangeFilter : IActionFilter
{
    private static readonly HashSet<(string Controller, string Action)> Allowed = new()
    {
        ("Admins", "Index"),
        ("Configuration", "ChangePassword"),
    };

    public void OnActionExecuting(ActionExecutingContext context)
    {
        if (!context.HttpContext.User.HasClaim(AdminAuthService.MustChangePasswordClaim, "1"))
            return;

        if (context.ActionDescriptor is ControllerActionDescriptor action &&
            Allowed.Contains((action.ControllerName, action.ActionName)))
            return;

        var isAjax = string.Equals(context.HttpContext.Request.Headers["X-Requested-With"], "XMLHttpRequest",
            StringComparison.OrdinalIgnoreCase);
        context.Result = isAjax
            ? new StatusCodeResult(StatusCodes.Status403Forbidden)
            : new RedirectToActionResult("Index", "Admins", new { area = "Manager" });
    }

    public void OnActionExecuted(ActionExecutedContext context) { }
}
