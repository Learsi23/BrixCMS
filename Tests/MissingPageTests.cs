using BrixCMS.Open.Controllers;
using BrixCMS.Open.Data;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace BrixCMS.Open.Tests;

public class MissingPageTests
{
    [Theory]
    [InlineData("nothing-here", 404)]
    [InlineData("draft", 404)]   // exists, but is not published
    [InlineData("about", 200)]
    public async Task MissingAndUnpublishedPages_Answer404(string slug, int status)
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using var db = new BrixDbContext(new DbContextOptionsBuilder<BrixDbContext>().UseSqlite(connection).Options);
        db.Database.EnsureCreated();
        db.Pages.Add(new Page { Id = Guid.NewGuid(), Title = "Draft", Slug = "draft" });
        db.Pages.Add(new Page { Id = Guid.NewGuid(), Title = "About", Slug = "about", IsPublished = true });
        db.SaveChanges();
        var controller = new CmsController(db) { ControllerContext = new() { HttpContext = new DefaultHttpContext() } };

        var result = Assert.IsType<ViewResult>(await controller.Index(slug));

        Assert.Equal(status, controller.Response.StatusCode);
        Assert.Equal(status == 404 ? "NotFound" : null, result.ViewName);
    }
}
