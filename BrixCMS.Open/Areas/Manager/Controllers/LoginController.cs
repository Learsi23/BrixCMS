using BrixCMS.Open.Data;
using BrixCMS.Open.Extensions;
using BrixCMS.Open.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BrixCMS.Open.Areas.Manager.Controllers;

// The only Manager-area controller that opts out of ManagerAreaAuthorizationConvention's default-deny.
[Area("Manager")]
[AllowAnonymous]
public class LoginController : Controller
{
    // Wrong TOTP codes allowed per password-verified login before it must start over.
    private const int MaxTwoFactorAttempts = 5;

    private readonly AdminAuthService _auth;

    public LoginController(AdminAuthService auth) => _auth = auth;

    // ── GET /admin/manager ────────────────────────────────────────
    [HttpGet]
    public IActionResult Index(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction("Index", "Manager");

        ViewBag.ReturnUrl = returnUrl;
        return View();
    }

    // ── POST /admin/manager ───────────────────────────────────────
    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(RateLimitPolicies.Login)]
    public async Task<IActionResult> Index(string email, string password, string? returnUrl = null)
    {
        var admin = await _auth.GetAdminByEmailAsync(email);

        if (admin == null ||
            !AdminAuthService.VerifyPassword(password, admin.PasswordHash, admin.PasswordSalt))
        {
            ViewBag.Error = "Incorrect email or password.";
            ViewBag.ReturnUrl = returnUrl;
            return View();
        }

        // Still on the seeded default password: the Manager stays on the Security page until it changes.
        if (password == AdminAuthService.DefaultPassword && !admin.MustChangePassword)
            await _auth.SetMustChangePasswordAsync(admin.Id, true);

        if (admin.TwoFactorEnabled)
        {
            // Partial auth: no cookie is issued yet, so a stolen/guessed password alone never
            // yields an authenticated HttpContext.User. Only a passed TOTP check below signs in.
            HttpContext.Session.SetString("AdminPreAuth", admin.Id.ToString());
            HttpContext.Session.Remove("AdminPreAuthFailures");
            return RedirectToAction("TwoFactor", new { returnUrl });
        }

        // Full auth
        await AdminAuthService.SignInAsync(HttpContext, admin);

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl);

        return RedirectToAction("Index", "Manager");
    }

    // ── GET /Manager/Login/TwoFactor ─────────────────────────────
    [HttpGet]
    public IActionResult TwoFactor(string? returnUrl = null)
    {
        if (HttpContext.Session.GetString("AdminPreAuth") == null)
            return RedirectToAction("Index");

        ViewBag.ReturnUrl = returnUrl;
        return View();
    }

    // ── POST /Manager/Login/TwoFactor ────────────────────────────
    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(RateLimitPolicies.TwoFactor)]
    public async Task<IActionResult> TwoFactor(string code, string? returnUrl = null)
    {
        var preAuthId = HttpContext.Session.GetString("AdminPreAuth");
        if (preAuthId == null) return RedirectToAction("Index");

        AdminUser? admin = int.TryParse(preAuthId, out var adminId)
            ? await _auth.GetAdminByIdAsync(adminId)
            : await _auth.GetAdminAsync();

        if (admin == null || admin.TwoFactorSecret == null ||
            !AdminAuthService.VerifyTotp(admin.TwoFactorSecret, code))
        {
            // After MaxTwoFactorAttempts wrong codes the half-finished login is discarded, so
            // guessing more codes means passing the rate-limited password step again.
            var failures = (HttpContext.Session.GetInt32("AdminPreAuthFailures") ?? 0) + 1;
            if (failures >= MaxTwoFactorAttempts)
            {
                HttpContext.Session.Remove("AdminPreAuth");
                HttpContext.Session.Remove("AdminPreAuthFailures");
                return RedirectToAction("Index", new { returnUrl });
            }
            HttpContext.Session.SetInt32("AdminPreAuthFailures", failures);

            ViewBag.Error = "Incorrect code. Please try again.";
            ViewBag.ReturnUrl = returnUrl;
            return View();
        }

        HttpContext.Session.Remove("AdminPreAuth");
        HttpContext.Session.Remove("AdminPreAuthFailures");
        await AdminAuthService.SignInAsync(HttpContext, admin);

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl);

        return RedirectToAction("Index", "Manager");
    }

    // ── GET /Manager/Login/Logout ─────────────────────────────────
    public async Task<IActionResult> Logout()
    {
        HttpContext.Session.Clear();
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction("Index");
    }
}
