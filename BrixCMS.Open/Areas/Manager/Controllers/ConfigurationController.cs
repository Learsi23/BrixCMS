using BrixCMS.Open.Data;
using BrixCMS.Open.Extensions;
using BrixCMS.Open.Models;
using BrixCMS.Open.Services;
using BrixCMS.Open.Services.Ingestion;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using OpenAI;
using QRCoder;
using System.ClientModel;
using System.Security.Claims;
using System.Text.Json;

namespace BrixCMS.Open.Areas.Manager.Controllers;

// Three areas share this controller, each with its own rule — every action states it explicitly:
//   Navbar & Footer   → [Authorize(Policy = "Permission:configuration")]
//   Chatbot / AI / PDFs → [Authorize(Policy = "Permission:chatbot")]
//   Account security + analytics → any signed-in admin (ManagerAreaAuthorizationConvention)
[Area("Manager")]
[Authorize]
[AutoValidateAntiforgeryToken]
public class ConfigurationController : Controller
{
    private readonly BrixDbContext _db;
    private readonly DataIngestor _ingestor;
    private readonly IWebHostEnvironment _env;
    private readonly SemanticSearch _search;
    private readonly AdminAuthService _auth;
    private readonly ApiKeyService _apiKeys;
    private readonly IConfiguration _configuration;
    private readonly ILogger<ConfigurationController> _logger;

    public ConfigurationController(
        BrixDbContext db,
        DataIngestor ingestor,
        IWebHostEnvironment env,
        SemanticSearch search,
        AdminAuthService auth,
        ApiKeyService apiKeys,
        IConfiguration configuration,
        ILogger<ConfigurationController> logger)
    {
        _db           = db;
        _ingestor     = ingestor;
        _env          = env;
        _search       = search;
        _auth         = auth;
        _apiKeys      = apiKeys;
        _configuration = configuration;
        _logger       = logger;
    }

    // ── Navbar & Footer ───────────────────────────────────────────────────────

    [Authorize(Policy = "Permission:configuration")]
    public IActionResult Index()
    {
        var siteConfig = _db.SiteConfig.FirstOrDefault(c => c.Key == "site");
        SiteSettings siteSettings = new();

        if (siteConfig != null && !string.IsNullOrEmpty(siteConfig.JsonData))
        {
            try
            {
                siteSettings = JsonSerializer.Deserialize<SiteSettings>(siteConfig.JsonData,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new();
            }
            catch { }
        }

        return View(new ConfiguracionViewModel { SiteSettings = siteSettings });
    }

    [HttpPost]
    [Authorize(Policy = "Permission:configuration")]
    public IActionResult SaveSiteSettings(SiteSettingsViewModel model)
    {
        var siteConfig = _db.SiteConfig.FirstOrDefault(c => c.Key == "site");
        SiteSettings siteSettings = new();

        if (siteConfig != null && !string.IsNullOrEmpty(siteConfig.JsonData))
        {
            try
            {
                siteSettings = JsonSerializer.Deserialize<SiteSettings>(siteConfig.JsonData,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new();
            }
            catch { }
        }

        siteSettings.Navbar = new NavbarSettings
        {
            SiteName        = model.NavbarSiteName        ?? "",
            BackgroundColor = model.NavbarBackgroundColor ?? "#ffffff",
            TextColor       = model.NavbarTextColor       ?? "#000000",
            Logo            = model.NavbarLogo            ?? "",
            LogoAltText     = model.NavbarLogoAltText     ?? "Logo",
            LogoWidth       = model.NavbarLogoWidth       ?? "150px",
            LogoLink        = model.NavbarLogoLink        ?? "/",
            IsSticky        = model.NavbarIsSticky,
            HasShadow       = model.NavbarHasShadow,
            PaddingVertical = model.NavbarPaddingVertical ?? "py-3",
            MenuItems       = model.MenuItems             ?? new(),
        };

        siteSettings.Footer = new FooterSettings
        {
            BackgroundColor       = model.FooterBackgroundColor       ?? "#1a1a1a",
            TextColor             = model.FooterTextColor             ?? "#ffffff",
            Logo                  = model.FooterLogo                  ?? "",
            LogoAltText           = model.FooterLogoAltText           ?? "Logo",
            LogoWidth             = model.FooterLogoWidth             ?? "150px",
            LogoPosition          = model.FooterLogoPosition          ?? "left",
            ShowPagesColumn       = model.FooterShowPagesColumn,
            PagesColumnTitle      = model.FooterPagesColumnTitle      ?? "Pages",
            Pages                 = model.FooterPages                 ?? new(),
            ShowSocialMediaColumn = model.FooterShowSocialMediaColumn,
            SocialMediaColumnTitle = model.FooterSocialMediaColumnTitle ?? "Follow us",
            SocialMedia           = model.SocialMedia                 ?? new(),
            ShowCopyrightRow      = model.FooterShowCopyrightRow,
            CompanyName           = model.CompanyName                 ?? "",
            CompanyNumber         = model.CompanyNumber               ?? "",
            CopyrightText         = model.CopyrightText               ?? "All rights reserved",
            ShowBuiltWith         = model.FooterShowBuiltWith,
            ShowHorizontalLine    = model.FooterShowHorizontalLine,
            PaddingVertical       = model.FooterPaddingVertical       ?? "py-6",
            ColumnsGap            = model.FooterColumnsGap            ?? "gap-8",
        };

        if (siteConfig == null)
        {
            siteConfig = new SiteConfig { Key = "site", JsonData = "{}" };
            _db.SiteConfig.Add(siteConfig);
        }
        siteConfig.JsonData = JsonSerializer.Serialize(siteSettings,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        _db.SaveChanges();
        TempData["Success"] = "Settings saved";
        return RedirectToAction(nameof(Index));
    }

    // ── Chatbot (PDFs + Ollama + Gemini) ──────────────────────────────────────

    [Authorize(Policy = "Permission:chatbot")]
    public async Task<IActionResult> Chatbot()
    {
        var dataPath = Path.Combine(_env.WebRootPath, "Data");
        if (!Directory.Exists(dataPath)) Directory.CreateDirectory(dataPath);

        var pdfFiles = Directory.GetFiles(dataPath, "*.pdf")
            .Select(f => new FileInfo(f))
            .OrderByDescending(f => f.LastWriteTime)
            .ToList();

        var savedKeys      = await _apiKeys.GetAllAsync();
        var activeConfig   = _apiKeys.GetActiveProviderConfig();

        ViewBag.OllamaUrl        = _apiKeys.GetOllamaUrl();
        ViewBag.OllamaModel      = activeConfig?.Provider == "ollama" ? activeConfig.Model : "";
        ViewBag.PdfFiles         = pdfFiles.Select(f => new PdfFileInfo
        {
            Name         = f.Name,
            Size         = f.Length,
            LastModified = f.LastWriteTime,
            FullPath     = f.FullName,
        }).ToList();
        ViewBag.SavedApiKeys     = savedKeys;
        ViewBag.ActiveProvider   = activeConfig?.Provider ?? "";
        ViewBag.ActiveModel      = activeConfig?.Model    ?? "";

        return View();
    }

    // ── Ollama ────────────────────────────────────────────────────────────────

    [HttpPost]
    [Authorize(Policy = "Permission:chatbot")]
    public async Task<IActionResult> SaveOllamaConfig(string url, string model)
    {
        url   = string.IsNullOrWhiteSpace(url)   ? "http://localhost:11434" : url.Trim();
        model = string.IsNullOrWhiteSpace(model) ? "llama3.2:3b" : model.Trim();

        await _apiKeys.SaveOllamaUrlAsync(url);
        await _apiKeys.SetActiveProviderAsync("ollama", model);
        TempData["ChatbotSuccess"] = $"Ollama configured: {model}";
        return RedirectToAction(nameof(Chatbot));
    }

    [HttpGet]
    [Authorize(Policy = "Permission:chatbot")]
    public async Task<IActionResult> GetOllamaModels()
    {
        try
        {
            var url = _apiKeys.GetOllamaUrl();
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            var response = await client.GetAsync($"{url}/api/tags");
            if (!response.IsSuccessStatusCode)
                return Json(new { ok = false, error = "Ollama not reachable" });

            var json = await response.Content.ReadAsStringAsync();
            var doc  = JsonDocument.Parse(json);
            var models = new List<string>();

            if (doc.RootElement.TryGetProperty("models", out var modelsArray))
            {
                foreach (var m in modelsArray.EnumerateArray())
                    if (m.TryGetProperty("name", out var nameProp))
                        models.Add(nameProp.GetString() ?? "");
            }

            return Json(new { ok = true, models });
        }
        catch
        {
            return Json(new { ok = false, error = "Cannot connect to Ollama" });
        }
    }

    [HttpPost]
    [Authorize(Policy = "Permission:chatbot")]
    public async Task PullOllamaModel([FromBody] JsonElement body)
    {
        Response.Headers.ContentType  = "text/event-stream";
        Response.Headers.CacheControl = "no-cache";

        var modelName = body.TryGetProperty("model", out var prop) ? prop.GetString()?.Trim() : null;
        if (string.IsNullOrWhiteSpace(modelName))
        {
            await Response.WriteAsync("data: {\"error\":\"Model name required\"}\n\n");
            return;
        }

        try
        {
            var url = _apiKeys.GetOllamaUrl();
            using var client = new HttpClient { Timeout = TimeSpan.FromMinutes(60) };

            var req = new HttpRequestMessage(HttpMethod.Post, $"{url}/api/pull")
            {
                Content = new StringContent(
                    JsonSerializer.Serialize(new { name = modelName, stream = true }),
                    System.Text.Encoding.UTF8, "application/json")
            };

            using var ollamaResp = await client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, HttpContext.RequestAborted);

            if (!ollamaResp.IsSuccessStatusCode)
            {
                var err = await ollamaResp.Content.ReadAsStringAsync();
                await Response.WriteAsync($"data: {{\"error\":{JsonSerializer.Serialize(err)}}}\n\n");
                return;
            }

            using var stream = await ollamaResp.Content.ReadAsStreamAsync();
            using var reader = new System.IO.StreamReader(stream);

            while (!reader.EndOfStream && !HttpContext.RequestAborted.IsCancellationRequested)
            {
                var line = await reader.ReadLineAsync();
                if (string.IsNullOrWhiteSpace(line)) continue;

                await Response.WriteAsync($"data: {line}\n\n");
                await Response.Body.FlushAsync();
            }

            if (!HttpContext.RequestAborted.IsCancellationRequested)
                await Response.WriteAsync($"data: {{\"done\":true,\"model\":{JsonSerializer.Serialize(modelName)}}}\n\n");
        }
        catch (OperationCanceledException) { /* client disconnected */ }
        catch (Exception ex)
        {
            await Response.WriteAsync($"data: {{\"error\":{JsonSerializer.Serialize(ex.Message)}}}\n\n");
        }
    }

    // ── Gemini API key management ────────────────────────────────────────────

    [HttpPost]
    [Authorize(Policy = "Permission:chatbot")]
    public async Task<IActionResult> SaveApiKey(string provider, string apiKey)
    {
        if (provider != "gemini" || string.IsNullOrWhiteSpace(apiKey))
        {
            TempData["AiError"] = "Invalid provider or empty key.";
            return RedirectToAction(nameof(Chatbot));
        }

        await _apiKeys.SaveKeyAsync(provider.ToLower(), apiKey.Trim());
        TempData["AiSuccess"] = "Gemini API key saved.";
        return RedirectToAction(nameof(Chatbot));
    }

    [HttpPost]
    [Authorize(Policy = "Permission:chatbot")]
    public async Task<IActionResult> DeleteApiKey(string provider)
    {
        await _apiKeys.DeleteKeyAsync(provider.ToLower());
        TempData["AiSuccess"] = "Gemini API key deleted.";
        return RedirectToAction(nameof(Chatbot));
    }

    [HttpPost]
    [Authorize(Policy = "Permission:chatbot")]
    public async Task<IActionResult> SetActiveProvider(string provider, string model)
    {
        if (string.IsNullOrWhiteSpace(provider) || string.IsNullOrWhiteSpace(model))
        {
            TempData["AiError"] = "Provider and model are required.";
            return RedirectToAction(nameof(Chatbot));
        }

        await _apiKeys.SetActiveProviderAsync(provider.ToLower(), model.Trim());
        TempData["AiSuccess"] = $"Active provider set to {provider} ({model}).";
        return RedirectToAction(nameof(Chatbot));
    }

    [HttpGet]
    [Authorize(Policy = "Permission:chatbot")]
    public async Task<IActionResult> TestApiKey([FromQuery] string provider)
    {
        var resolved = ApiKeyService.KnownProviders.TryGetValue(provider.ToLower(), out var info);
        if (!resolved)
            return Json(new { ok = false, error = "Unknown provider." });

        var key = _apiKeys.GetDecryptedKeySync(provider.ToLower());
        if (key == null)
            return Json(new { ok = false, error = "No key saved for this provider." });

        try
        {
            var oai = new OpenAIClient(
                new ApiKeyCredential(key),
                new OpenAIClientOptions { Endpoint = new Uri(info.Endpoint) });
            var chat = oai.GetChatClient(info.DefaultModel).AsIChatClient();
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            var resp = await chat.GetResponseAsync("Reply with just: OK", cancellationToken: cts.Token);
            return Json(new { ok = true, reply = resp.Text?.Trim() });
        }
        catch (Exception ex)
        {
            return Json(new { ok = false, error = ex.Message });
        }
    }

    // ── PDFs ──────────────────────────────────────────────────────────────────

    [HttpPost]
    [Authorize(Policy = "Permission:chatbot")]
    public async Task<IActionResult> UploadPdf(IFormFile file)
    {
        if (file == null || file.Length == 0 || !file.FileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
        {
            TempData["ChatbotError"] = "Please select a valid PDF file.";
            return RedirectToAction(nameof(Chatbot));
        }

        var dataPath = Path.Combine(_env.WebRootPath, "Data");
        Directory.CreateDirectory(dataPath);
        var filePath = SafePath.ResolveEntry(dataPath, Path.GetFileName(file.FileName));
        if (filePath == null)
        {
            TempData["ChatbotError"] = "Invalid file name.";
            return RedirectToAction(nameof(Chatbot));
        }

        await using (var stream = new FileStream(filePath, FileMode.Create))
            await file.CopyToAsync(stream);

        try
        {
            await _ingestor.IngestPdfAsync(filePath);
            TempData["ChatbotSuccess"] = $"'{file.FileName}' uploaded and indexed.";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error ingesting PDF {File}", file.FileName);
            TempData["ChatbotError"] = $"Uploaded but indexing failed: {ex.Message}";
        }

        return RedirectToAction(nameof(Chatbot));
    }

    [HttpPost]
    [Authorize(Policy = "Permission:chatbot")]
    public async Task<IActionResult> DeletePdf(string fileName)
    {
        if (string.IsNullOrEmpty(fileName)) return RedirectToAction(nameof(Chatbot));

        var filePath = SafePath.ResolveEntry(Path.Combine(_env.WebRootPath, "Data"), fileName);
        if (filePath != null && System.IO.File.Exists(filePath))
        {
            System.IO.File.Delete(filePath);
            await _search.DeleteDocumentAsync(Path.GetFileName(filePath));
            TempData["ChatbotSuccess"] = $"'{fileName}' deleted.";
        }

        return RedirectToAction(nameof(Chatbot));
    }

    [HttpPost]
    [Authorize(Policy = "Permission:chatbot")]
    public async Task<IActionResult> ReingestAll()
    {
        var dataPath = Path.Combine(_env.WebRootPath, "Data");
        var pdfs     = Directory.Exists(dataPath) ? Directory.GetFiles(dataPath, "*.pdf") : Array.Empty<string>();
        int count    = 0;

        foreach (var file in pdfs)
        {
            try { await _ingestor.IngestPdfAsync(file); count++; }
            catch (Exception ex) { _logger.LogError(ex, "Reingest failed: {File}", file); }
        }

        TempData["ChatbotSuccess"] = $"Re-indexed {count} PDF(s).";
        return RedirectToAction(nameof(Chatbot));
    }

    // ── Account security ──────────────────────────────────────────────────────
    // Always acts on the admin behind the auth cookie (id claim), never on Session["AdminEmail"],
    // which idles out long before the cookie does.

    [HttpPost]
    public async Task<IActionResult> ChangeEmail(string newEmail)
    {
        newEmail = newEmail?.Trim() ?? "";
        if (!AdminAuthService.IsValidEmail(newEmail))
        {
            TempData["AccountError"] = "That is not a valid email address.";
            return RedirectToAction("Index", "Admins");
        }
        var admin = await _auth.GetCurrentAdminAsync(User);
        if (admin == null) return RedirectToAction("Index", "Admins");
        if (await _auth.EmailInUseAsync(newEmail, exceptId: admin.Id))
        {
            TempData["AccountError"] = "Another admin already uses that email.";
            return RedirectToAction("Index", "Admins");
        }

        await _auth.UpdateEmailAsync(admin.Id, newEmail);
        HttpContext.Session.SetString("AdminEmail", newEmail);
        TempData["AccountSuccess"] = "Email updated.";
        return RedirectToAction("Index", "Admins");
    }

    [HttpPost]
    public async Task<IActionResult> ChangePassword(string currentPassword, string newPassword, string confirmPassword)
    {
        var admin = await _auth.GetCurrentAdminAsync(User);
        if (admin == null) return RedirectToAction("Index", "Admins");

        if (!AdminAuthService.VerifyPassword(currentPassword, admin.PasswordHash, admin.PasswordSalt))
        {
            TempData["AccountError"] = "Current password is incorrect.";
            return RedirectToAction("Index", "Admins");
        }
        if (newPassword != confirmPassword)
        {
            TempData["AccountError"] = "New passwords do not match.";
            return RedirectToAction("Index", "Admins");
        }
        if (string.IsNullOrEmpty(newPassword) || newPassword.Length < 8)
        {
            TempData["AccountError"] = "Password must be at least 8 characters.";
            return RedirectToAction("Index", "Admins");
        }
        if (newPassword == AdminAuthService.DefaultPassword)
        {
            TempData["AccountError"] = "Choose a password other than the default one.";
            return RedirectToAction("Index", "Admins");
        }

        // Rotates the SecurityStamp: every other session is revoked, this one is re-issued.
        var updated = await _auth.UpdatePasswordAsync(admin.Id, newPassword);
        if (updated != null) await AdminAuthService.SignInAsync(HttpContext, updated);
        TempData["AccountSuccess"] = "Password updated. Other sessions were signed out.";
        return RedirectToAction("Index", "Admins");
    }

    [HttpPost]
    public IActionResult GenerateTotpSetup()
    {
        var secret = AdminAuthService.GenerateTotpSecret();
        HttpContext.Session.SetString("PendingTotpSecret", secret);
        var email  = User.FindFirst(ClaimTypes.Email)?.Value ?? "admin";
        var otpUrl = AdminAuthService.GetOtpAuthUrl(secret, email);

        using var qrGenerator = new QRCodeGenerator();
        using var qrData      = qrGenerator.CreateQrCode(otpUrl, QRCodeGenerator.ECCLevel.Q);
        using var qrCode      = new PngByteQRCode(qrData);
        var qrBase64          = Convert.ToBase64String(qrCode.GetGraphic(10));

        return Json(new { secret, otpUrl, qrBase64 });
    }

    [HttpPost]
    public async Task<IActionResult> EnableTwoFactor(string totpCode)
    {
        var admin         = await _auth.GetCurrentAdminAsync(User);
        var pendingSecret = HttpContext.Session.GetString("PendingTotpSecret");

        if (admin == null || string.IsNullOrEmpty(pendingSecret))
        {
            TempData["AccountError"] = "Session expired. Restart 2FA setup.";
            return RedirectToAction("Index", "Admins");
        }
        if (!AdminAuthService.VerifyTotp(pendingSecret, totpCode))
        {
            TempData["AccountError"] = "Incorrect code. Try again.";
            return RedirectToAction("Index", "Admins");
        }

        // Rotates the SecurityStamp: sessions opened with the password alone are revoked.
        var updated = await _auth.SetTwoFactorAsync(admin.Id, true, pendingSecret);
        if (updated != null) await AdminAuthService.SignInAsync(HttpContext, updated);
        HttpContext.Session.Remove("PendingTotpSecret");
        TempData["AccountSuccess"] = "Two-factor authentication enabled.";
        return RedirectToAction("Index", "Admins");
    }

    [HttpPost]
    public async Task<IActionResult> DisableTwoFactor(string password)
    {
        var admin = await _auth.GetCurrentAdminAsync(User);
        if (admin == null) return RedirectToAction("Index", "Admins");

        if (!AdminAuthService.VerifyPassword(password, admin.PasswordHash, admin.PasswordSalt))
        {
            TempData["AccountError"] = "Incorrect password.";
            return RedirectToAction("Index", "Admins");
        }

        var updated = await _auth.SetTwoFactorAsync(admin.Id, false, null);
        if (updated != null) await AdminAuthService.SignInAsync(HttpContext, updated);
        TempData["AccountSuccess"] = "Two-factor authentication disabled.";
        return RedirectToAction("Index", "Admins");
    }

    // ── Analytics (AJAX) ─────────────────────────────────────────────────────

    [HttpGet]
    public async Task<IActionResult> AnalyticsStats([FromQuery] string? period = "week")
    {
        var since = period switch
        {
            "today" => DateTime.UtcNow.Date,
            "month" => new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1),
            "all"   => DateTime.MinValue,
            _       => DateTime.UtcNow.AddDays(-7),
        };
        var views    = await _db.PageViews.Where(v => v.ViewedAt >= since).ToListAsync();
        var topPages = views
            .GroupBy(v => v.Slug)
            .Select(g => new { slug = g.Key, count = g.Count() })
            .OrderByDescending(x => x.count)
            .Take(10)
            .ToList();
        return Json(new { totalViews = views.Count, topPages });
    }
}

// ── ViewModels ────────────────────────────────────────────────────────────────

public class ConfiguracionViewModel
{
    public SiteSettings SiteSettings { get; set; } = new();
}

public class PdfFileInfo
{
    public string Name { get; set; } = "";
    public long Size { get; set; }
    public DateTime LastModified { get; set; }
    public string FullPath { get; set; } = "";

    public string FormattedSize => Size switch
    {
        < 1024           => $"{Size} B",
        < 1024 * 1024    => $"{Size / 1024.0:F1} KB",
        _                => $"{Size / (1024.0 * 1024.0):F1} MB",
    };
}

// The browser sends nothing for an unticked box, so the bool properties must default to false.
public class SiteSettingsViewModel
{
    public string? NavbarSiteName { get; set; }
    public string? NavbarBackgroundColor { get; set; }
    public string? NavbarTextColor { get; set; }
    public string? NavbarLogo { get; set; }
    public string? NavbarLogoAltText { get; set; }
    public string? NavbarLogoWidth { get; set; }
    public string? NavbarLogoLink { get; set; }
    public bool NavbarIsSticky { get; set; }
    public bool NavbarHasShadow { get; set; }
    public string? NavbarPaddingVertical { get; set; }
    public List<MenuItemConfig>? MenuItems { get; set; }

    public string? FooterBackgroundColor { get; set; }
    public string? FooterTextColor { get; set; }
    public string? FooterLogo { get; set; }
    public string? FooterLogoAltText { get; set; }
    public string? FooterLogoWidth { get; set; }
    public string? FooterLogoPosition { get; set; }
    public bool FooterShowPagesColumn { get; set; }
    public string? FooterPagesColumnTitle { get; set; }
    public List<MenuItemConfig>? FooterPages { get; set; }
    public bool FooterShowSocialMediaColumn { get; set; }
    public string? FooterSocialMediaColumnTitle { get; set; }
    public List<SocialMediaConfig>? SocialMedia { get; set; }
    public bool FooterShowCopyrightRow { get; set; }
    public string? CompanyName { get; set; }
    public string? CompanyNumber { get; set; }
    public string? CopyrightText { get; set; }
    public bool FooterShowBuiltWith { get; set; }
    public bool FooterShowHorizontalLine { get; set; }
    public string? FooterPaddingVertical { get; set; }
    public string? FooterColumnsGap { get; set; }
}
