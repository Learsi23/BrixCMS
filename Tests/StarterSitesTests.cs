using BrixCMS.Open.Data;
using BrixCMS.Open.Models;
using BrixCMS.Open.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using System.Runtime.CompilerServices;
using System.Text.Json;

namespace BrixCMS.Open.Tests;

public class StarterSitesTests
{
    public static TheoryData<string> All => new(StarterSites.Names);

    private static string WebRoot([CallerFilePath] string here = "") =>
        Path.Combine(Path.GetDirectoryName(here)!, "..", "BrixCMS.Open", "wwwroot");

    private static IEnumerable<StarterBlock> Flatten(IEnumerable<StarterBlock> blocks) =>
        blocks.SelectMany(b => Flatten(b.Children).Prepend(b));

    [Fact]
    public void Names_AreTheOnesOfferedByDotnetNew() =>
        Assert.Equal(["blank", "blog", "portfolio", "restaurant", "shop"], StarterSites.Names);

    [Fact]
    public void Load_UnknownName_SaysWhichOnesExist()
    {
        var error = Assert.Throws<InvalidOperationException>(() => StarterSites.Load("nope"));
        Assert.Contains("restaurant", error.Message);
    }

    [Fact]
    public void Load_WithoutAChoice_IsBlank()
    {
        Assert.Equal("My site", StarterSites.Load(null).SiteName);
        Assert.Equal("My site", StarterSites.Load("BRIX_STARTER_SITE_PLACEHOLDER").SiteName);
    }

    // "dotnet new" replaces the placeholder in every file, so code that compares with it breaks.
    [Fact]
    public void Placeholder_IsOnlyInTheSettings() =>
        Assert.DoesNotContain("BRIX_STARTER_SITE_PLACEHOLDER",
            File.ReadAllText(Path.Combine(WebRoot(), "..", "Services", "StarterSites.cs")));

    [Theory, MemberData(nameof(All))]
    public void Blocks_UseTypesAndFieldsThatExist(string name)
    {
        // Every block class, by name: the same list Program.cs registers one by one.
        var types = typeof(StarterSites).Assembly.GetTypes().Where(t => t.IsClass).ToLookup(t => t.Name);
        foreach (var block in Flatten(StarterSites.Load(name).Pages.SelectMany(p => p.Blocks)))
        {
            var type = types[block.Type].FirstOrDefault(t => t.Namespace!.StartsWith("BrixCMS.Open.Models"));
            Assert.True(type != null, $"Unknown block {block.Type}");
            foreach (var field in block.Data.Keys)
                Assert.True(type!.GetProperty(field) != null, $"{block.Type} has no field {field}");
        }
    }

    [Theory, MemberData(nameof(All))]
    public void PicturesAndLinks_Exist(string name)
    {
        var site = StarterSites.Load(name);
        var addresses = site.Pages.Select(p => p.Parent == null ? "/" + p.Slug : $"/{p.Parent}/{p.Slug}").Append("/Manager").ToHashSet();
        var values = Flatten(site.Pages.SelectMany(p => p.Blocks)).SelectMany(b => b.Data.Values)
            .Select(v => v.ValueKind == JsonValueKind.Object ? v.GetProperty("Value").GetString()! : v.GetString()!)
            .Concat(site.Pages.Select(p => p.Image));

        foreach (var value in values.Where(v => v.StartsWith('/') && !v.Contains(' ')))
        {
            if (value.StartsWith("/images/")) Assert.True(File.Exists(WebRoot() + value), value);
            else Assert.Contains(value, addresses);
        }
    }

    [Theory, MemberData(nameof(All))]
    public void SeedIfEmpty_RunsOnce_AndPagesAreNotThrowaway(string name)
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using var db = new BrixDbContext(new DbContextOptionsBuilder<BrixDbContext>().UseSqlite(connection).Options);
        db.Database.EnsureCreated();

        StarterSites.SeedIfEmpty(db, name);
        var count = db.Pages.Count();
        StarterSites.SeedIfEmpty(db, "blank");

        Assert.Equal(StarterSites.Load(name).Pages.Count, count);
        Assert.Equal(count, db.Pages.Count());
        Assert.Equal("Home", db.Pages.Single(p => p.Slug == "").Title);
        // Pages marked as seed are deleted when another page is published.
        Assert.DoesNotContain(db.Pages, p => p.IsSeed);
        var menu = JsonSerializer.Deserialize<SiteSettings>(db.SiteConfig.Single().JsonData!)!.Navbar;
        Assert.Equal(db.Pages.Count(p => p.ParentId == null), menu.MenuItems.Count);
    }
}
