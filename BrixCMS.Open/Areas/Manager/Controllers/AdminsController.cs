using BrixCMS.Open.Data;
using BrixCMS.Open.Extensions.Authorization;
using BrixCMS.Open.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace BrixCMS.Open.Areas.Manager.Controllers;

[Area("Manager")]
[Authorize]
public class AdminsController : Controller
{
    private readonly AdminAuthService _auth;
    private readonly BrixDbContext _db;

    public AdminsController(AdminAuthService auth, BrixDbContext db)
    {
        _auth = auth;
        _db   = db;
    }

    private bool CurrentUserIsOwner() =>
        User.HasClaim("AdminIsOwner", "1");

    // ── GET /Manager/Admins ───────────────────────────────────────
    // Accessible to all authenticated admins (including members)
    // so they can manage their own password / 2FA.
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        // Resolved from the auth cookie, not Session — Session idles out after 60 min while the
        // cookie lives 24 h, which used to leave this page without a current user.
        var currentUser = await _auth.GetCurrentAdminAsync(User);

        ViewBag.CurrentEmail     = currentUser?.Email ?? "";
        ViewBag.CurrentUser      = currentUser;
        ViewBag.TwoFactorEnabled = currentUser?.TwoFactorEnabled ?? false;
        ViewBag.IsOwner          = CurrentUserIsOwner();
        ViewBag.MustChangePassword = currentUser?.MustChangePassword ?? false;

        var admins = await _auth.GetAllAdminsAsync();
        return View(admins);
    }

    // ── POST /Manager/Admins/Create ───────────────────────────────
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = AdminAuthorizationPolicies.OwnerOnly)]
    public async Task<IActionResult> Create(string email, string name, string password, string[]? permissions)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            TempData["Error"] = "Email and password are required.";
            return RedirectToAction("Index");
        }

        email = email.Trim();
        if (!AdminAuthService.IsValidEmail(email))
        {
            TempData["Error"] = "That is not a valid email address.";
            return RedirectToAction("Index");
        }

        if (await _auth.EmailInUseAsync(email))
        {
            TempData["Error"] = $"An admin with email '{email}' already exists.";
            return RedirectToAction("Index");
        }

        var permsJson = JsonSerializer.Serialize(permissions ?? Array.Empty<string>());
        await _auth.CreateAdminAsync(email, name, password, "member", permsJson);
        TempData["Success"] = $"Team member '{email}' created successfully.";
        return RedirectToAction("Index");
    }

    // ── POST /Manager/Admins/EditPermissions ──────────────────────
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = AdminAuthorizationPolicies.OwnerOnly)]
    public async Task<IActionResult> EditPermissions(int id, string[]? permissions)
    {
        var user = await _db.AdminUsers.FindAsync(id);
        if (user == null || user.IsOwner)
        {
            TempData["Error"] = "Cannot modify owner permissions.";
            return RedirectToAction("Index");
        }

        var permsJson = JsonSerializer.Serialize(permissions ?? Array.Empty<string>());
        await _auth.UpdatePermissionsAsync(id, permsJson);
        TempData["Success"] = $"Permissions updated for {user.Email}.";
        return RedirectToAction("Index");
    }

    // ── POST /Manager/Admins/Delete ───────────────────────────────
    // The deleted admin's cookie stops working on its next request (AdminCookieEvents).
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = AdminAuthorizationPolicies.OwnerOnly)]
    public async Task<IActionResult> Delete(int id)
    {
        var deleted = await _auth.DeleteAdminAsync(id);
        TempData[deleted ? "Success" : "Error"] = deleted
            ? "Team member removed."
            : "Cannot delete the owner account.";

        return RedirectToAction("Index");
    }
}
