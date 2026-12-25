using BrixCMS.Open.Data;
using BrixCMS.Open.Extensions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;

namespace BrixCMS.Open.Controllers;

public class CmsController : Controller
{
    private readonly BrixDbContext _db;
    public CmsController(BrixDbContext db) => _db = db;

    public async Task<IActionResult> Index(string slug)
    {
        if (string.IsNullOrEmpty(slug))
        {
            var home = await _db.Pages
                .Where(p => p.IsPublished && p.ParentId == null)
                .OrderBy(p => p.SortOrder)
                .FirstOrDefaultAsync();

            if (home == null)
                return Missing("This site has no pages yet");

            if (string.IsNullOrEmpty(home.Slug))
            {
                home.Blocks = await _db.Blocks
                    .Where(b => b.PageId == home.Id)
                    .OrderBy(b => b.SortOrder)
                    .ToListAsync();
                return View(home);
            }

            return Redirect("/" + home.Slug);
        }

        var page = await _db.Pages.ResolveByPathAsync(slug);

        // An unpublished page looks the same as a missing one: visitors need not know it exists.
        if (page == null || !page.IsPublished) return Missing("Page not found");

        page.Blocks = await _db.Blocks
            .Where(b => b.PageId == page.Id)
            .OrderBy(b => b.SortOrder)
            .ToListAsync();

        var ua = Request.Headers.UserAgent.ToString();
        var referrer = Request.Headers.Referer.ToString();
        _db.PageViews.Add(new PageView
        {
            Slug = slug ?? "/",
            UserAgent = ua.Length > 200 ? ua[..200] : ua,
            Referrer = referrer.Length > 500 ? referrer[..500] : referrer,
        });
        await _db.SaveChangesAsync();

        return View(page);
    }

    private ViewResult Missing(string title)
    {
        ViewData["Title"] = title;
        Response.StatusCode = StatusCodes.Status404NotFound;
        return View("NotFound");
    }
}
