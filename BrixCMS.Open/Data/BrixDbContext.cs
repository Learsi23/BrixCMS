using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;

namespace BrixCMS.Open.Data;

public class BrixDbContext : DbContext
{
    public BrixDbContext(DbContextOptions<BrixDbContext> options) : base(options) { }

    public DbSet<Page> Pages { get; set; }
    public DbSet<Block> Blocks { get; set; }
    public DbSet<SiteConfig> SiteConfig { get; set; }
    public DbSet<AdminUser> AdminUsers { get; set; }
    public DbSet<PageView> PageViews { get; set; }
    public DbSet<Subscriber> Subscribers { get; set; }
    public DbSet<AiUsageLog> AiUsageLogs { get; set; }
    public DbSet<ApiKey> ApiKeys { get; set; }
    public DbSet<PageVersion> PageVersions { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ApiKey>()
            .HasIndex(k => k.Provider)
            .IsUnique();

        modelBuilder.Entity<Page>()
            .HasMany(p => p.Children)
            .WithOne(p => p.Parent)
            .HasForeignKey(p => p.ParentId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class Page
{
    public Guid Id { get; set; }
    [Required] public string Title { get; set; }
    public string? Slug { get; set; }
    public string? JsonData { get; set; }
    public List<Block>? Blocks { get; set; } = new();
    public bool IsPublished { get; set; } = false;
    public DateTime? PublishedAt { get; set; }
    public int SortOrder { get; set; } = 0;
    public bool IsSeed { get; set; } = false;

    public string? PageType { get; set; } = "standard";
    public string? MetaDescription { get; set; }
    public string? OgImage { get; set; }
    public string? MetaKeywords { get; set; }

    /// <summary>
    /// Optional parent page id. When set, the page is rendered at /{parent.Slug}/{this.Slug}
    /// and appears nested under its parent in the page list. Null = top-level page.
    /// </summary>
    public Guid? ParentId { get; set; }
    public Page? Parent { get; set; }
    public List<Page> Children { get; set; } = new();
}
public class Block
{
    public Guid Id { get; set; }
    public string? Type { get; set; }
    public int SortOrder { get; set; }

    public string? JsonData { get; set; }

    public Guid PageId { get; set; }

    public Guid? ParentId { get; set; }
}

public class SiteConfig
{
    public int Id { get; set; }   // 0 = auto-increment; do not set to 1 to allow multiple entries
    public string Key { get; set; } = "site";
    public string? JsonData { get; set; }
}

public class AdminUser
{
    public int Id { get; set; }
    public string Email { get; set; } = "";
    public string Name { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string PasswordSalt { get; set; } = "";
    public bool TwoFactorEnabled { get; set; } = false;
    public string? TwoFactorSecret { get; set; }
    public bool IsOwner { get; set; } = false;
    public string? Role { get; set; }        // "owner" | "admin" | "member" — null treated as "admin"
    public string? Permissions { get; set; } // JSON array, e.g. ["media","backup"] — used when Role=="member"
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    // Rotated on password / 2FA changes; auth cookies carrying an older value are rejected.
    public string SecurityStamp { get; set; } = Guid.NewGuid().ToString("N");
    // Set for the seeded default-password admin and after a recovery reset; the Manager stays on
    // the Security page until a new password is chosen.
    public bool MustChangePassword { get; set; }
}

public class PageView
{
    public int Id { get; set; }
    public DateTime ViewedAt { get; set; } = DateTime.UtcNow;
    public string Slug { get; set; } = "";
    public string? UserAgent { get; set; }
    public string? Referrer { get; set; }
}

public class Subscriber
{
    public int Id { get; set; }
    [Required, EmailAddress] public string Email { get; set; } = "";
    public string? Name { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Full-page undo history. A snapshot captures a page's own fields plus every block (roots and
/// children, with their ORIGINAL ids preserved) as they were at one instant — see
/// <see cref="BrixCMS.Open.Services.PageVersionService"/>.
/// </summary>
public class PageVersion
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PageId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string? CreatedByEmail { get; set; }

    /// <summary>Short human label, e.g. "Autosave" or "Before restore".</summary>
    public string Label { get; set; } = "Autosave";

    // Snapshotted page fields (everything PublishPage can change).
    public string Title { get; set; } = "";
    public string? Slug { get; set; }
    public string? JsonData { get; set; }
    public string? MetaDescription { get; set; }
    public string? OgImage { get; set; }
    public string? MetaKeywords { get; set; }

    /// <summary>JSON array of { OriginalId, Type, JsonData, SortOrder, ParentId }.</summary>
    public string BlocksJson { get; set; } = "[]";
}

public class AiUsageLog
{
    public int Id { get; set; }
    public DateTime CreatedAt { get; set; }
    public string Operation { get; set; } = "";
    public string Provider { get; set; } = "";
    public string Model { get; set; } = "";
    public int InputTokens { get; set; }
    public int OutputTokens { get; set; }
    public decimal EstimatedCostUsd { get; set; }
}

