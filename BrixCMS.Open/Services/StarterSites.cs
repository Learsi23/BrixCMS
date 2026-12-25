using BrixCMS.Open.Data;
using BrixCMS.Open.Models;
using System.Reflection;
using System.Text.Json;

namespace BrixCMS.Open.Services;

/// <summary>
/// The pages, menu and footer a new site starts with. Each starter site is a JSON file in
/// /StarterSites, chosen with "StarterSite" in appsettings.json (or
/// <c>dotnet new brixcms --StarterSite restaurant</c>). To add one, add a file.
/// </summary>
public static class StarterSites
{
    public const string Default = "blank";

    // A cloned repository still has the placeholder that "dotnet new" replaces in appsettings.json.
    // Only its ending is written here: the full text would be replaced in this file too.
    private const string PlaceholderEnding = "_PLACEHOLDER";
    private const string Prefix = "StarterSites/";

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    /// <summary>Names of the starter sites included in this build.</summary>
    public static IReadOnlyList<string> Names { get; } = typeof(StarterSites).Assembly
        .GetManifestResourceNames()
        .Where(n => n.StartsWith(Prefix) && n.EndsWith(".json"))
        .Select(n => n[Prefix.Length..^".json".Length])
        .Order()
        .ToList();

    /// <summary>Creates the starter site. Does nothing when the site already has pages or settings.</summary>
    public static void SeedIfEmpty(BrixDbContext db, string? name = null)
    {
        if (db.Pages.Any() || db.SiteConfig.Any(c => c.Key == "site"))
            return;

        var site = Load(name);
        var ids = site.Pages.ToDictionary(p => p.Slug, _ => Guid.NewGuid());

        // Parents first, so their rows exist before the subpages that point at them.
        foreach (var (page, order) in site.Pages.Select((p, i) => (p, i)).OrderBy(x => x.p.Parent != null))
        {
            db.Pages.Add(new Page
            {
                Id = ids[page.Slug],
                ParentId = page.Parent == null ? null : ids[page.Parent],
                Title = page.Title,
                Slug = page.Slug,
                IsPublished = true,
                PublishedAt = DateTime.UtcNow,
                SortOrder = order,
                PageType = "standard",
                MetaDescription = page.Description,
                OgImage = page.Image,
                JsonData = JsonSerializer.Serialize(new
                {
                    BackgroundColor = new { Value = page.Background },
                    FontFamily = new { Value = page.Font },
                }),
            });
            AddBlocks(db, ids[page.Slug], null, page.Blocks);
        }

        db.SiteConfig.Add(new SiteConfig { Key = "site", JsonData = JsonSerializer.Serialize(Settings(site)) });
        db.SaveChanges();
    }

    /// <summary>Reads a starter site. Throws when the name is unknown, with the names to choose from.</summary>
    public static StarterSite Load(string? name)
    {
        name = string.IsNullOrWhiteSpace(name) || name.EndsWith(PlaceholderEnding) ? Default : name.Trim().ToLowerInvariant();
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream($"{Prefix}{name}.json")
            ?? throw new InvalidOperationException(
                $"Unknown StarterSite \"{name}\" in the settings. Choose one of: {string.Join(", ", Names)}.");
        return JsonSerializer.Deserialize<StarterSite>(stream, JsonOptions)!;
    }

    private static void AddBlocks(BrixDbContext db, Guid pageId, Guid? parentId, List<StarterBlock> blocks)
    {
        for (var i = 0; i < blocks.Count; i++)
        {
            var id = Guid.NewGuid();
            db.Blocks.Add(new Block
            {
                Id = id,
                PageId = pageId,
                ParentId = parentId,
                Type = blocks[i].Type,
                SortOrder = i,
                // "Title": "Hi" is short for { "Value": "Hi" }; pictures can also give a Height.
                JsonData = JsonSerializer.Serialize(blocks[i].Data.ToDictionary(
                    f => f.Key,
                    f => f.Value.ValueKind == JsonValueKind.Object ? (object)f.Value : new { Value = f.Value.GetString() })),
            });
            AddBlocks(db, pageId, id, blocks[i].Children);
        }
    }

    private static SiteSettings Settings(StarterSite site)
    {
        List<MenuItemConfig> Menu() => site.Pages.Where(p => p.Parent == null).Select(p => new MenuItemConfig
        {
            CustomText = p.Title,
            CustomUrl = p.Slug == "" ? "/" : "",
            IsCustomUrl = p.Slug == "",
            PageSlug = p.Slug,
        }).ToList();

        return new SiteSettings
        {
            Navbar = new NavbarSettings
            {
                SiteName = site.SiteName,
                BackgroundColor = site.Colors.Background,
                TextColor = site.Colors.Text,
                LogoAltText = site.SiteName,
                HasShadow = false,
                PaddingVertical = "py-5",
                MenuItems = Menu(),
            },
            Footer = new FooterSettings
            {
                BackgroundColor = site.Colors.FooterBackground,
                TextColor = site.Colors.FooterText,
                LogoAltText = site.SiteName,
                ShowPagesColumn = site.Sample,
                Pages = Menu(),
                ShowSocialMediaColumn = false,
                CompanyName = site.SiteName,
                CopyrightText = site.Sample ? "Sample site: replace the texts and pictures with your own" : "All rights reserved",
                ShowHorizontalLine = site.Sample,
                PaddingVertical = "py-8",
            },
        };
    }
}

/// <summary>A starter site file.</summary>
public class StarterSite
{
    public string SiteName { get; set; } = "";
    /// <summary>True when it shows a made-up business, false for a bare start.</summary>
    public bool Sample { get; set; }
    public StarterColors Colors { get; set; } = new();
    public List<StarterPage> Pages { get; set; } = [];
}

/// <summary>Colors of the menu and the footer.</summary>
public class StarterColors
{
    public string Background { get; set; } = "#FFFFFF";
    public string Text { get; set; } = "#111827";
    public string FooterBackground { get; set; } = "#F8FAFC";
    public string FooterText { get; set; } = "#475569";
}

/// <summary>A page. The home page has an empty slug; <see cref="Parent"/> is the slug of another page.</summary>
public class StarterPage
{
    public string Title { get; set; } = "";
    public string Slug { get; set; } = "";
    public string? Parent { get; set; }
    public string Description { get; set; } = "";
    public string Image { get; set; } = "";
    public string Background { get; set; } = "#FFFFFF";
    public string Font { get; set; } = "";
    public List<StarterBlock> Blocks { get; set; } = [];
}

/// <summary>A block, its field values and the blocks inside it.</summary>
public class StarterBlock
{
    public string Type { get; set; } = "";
    public Dictionary<string, JsonElement> Data { get; set; } = [];
    public List<StarterBlock> Children { get; set; } = [];
}
