using BrixCMS.Open.Extensions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;

namespace BrixCMS.Open.Controllers;

/// <summary>
/// Serves images with on-the-fly resizing, format conversion, and quality control.
/// URL pattern: /img/{*path}?width=800&quality=80&format=webp
/// </summary>
[Route("img")]
[Microsoft.AspNetCore.RateLimiting.EnableRateLimiting(RateLimitPolicies.Images)]
public class ImageController : Controller
{
    private readonly IWebHostEnvironment _env;
    private readonly IMemoryCache _cache;
    private readonly ILogger<ImageController> _logger;

    private static readonly TimeSpan CacheDuration = TimeSpan.FromDays(7);

    public ImageController(IWebHostEnvironment env, IMemoryCache cache, ILogger<ImageController> logger)
    {
        _env = env;
        _cache = cache;
        _logger = logger;
    }

    [HttpGet("{*imagePath}")]
    [ResponseCache(Duration = 604800, Location = ResponseCacheLocation.Any, VaryByQueryKeys = ["width", "quality", "format"])]
    public async Task<IActionResult> Serve(
        string imagePath,
        [FromQuery] int? width,
        [FromQuery] int quality = 82,
        [FromQuery] string? format = null)
    {
        if (string.IsNullOrWhiteSpace(imagePath))
            return NotFound();

        imagePath = imagePath.Replace('\\', '/').TrimStart('/');

        // Resolve physical path: check uploads/ first, then images/. SafePath also rejects drive
        // letters — "/img/C:/..." used to make Path.Combine drop wwwroot entirely on Windows.
        var physicalPath = SafePath.Resolve(Path.Combine(_env.WebRootPath, "uploads"), imagePath);
        if (physicalPath == null || !System.IO.File.Exists(physicalPath))
            physicalPath = SafePath.Resolve(Path.Combine(_env.WebRootPath, "images"), imagePath);

        if (physicalPath == null || !System.IO.File.Exists(physicalPath))
            return NotFound();

        // Clamp values
        quality = Math.Clamp(quality, 10, 100);
        if (width.HasValue)
            width = Math.Clamp(width.Value, 1, 4000);

        // Normalize format
        var outputFormat = format?.ToLowerInvariant() switch
        {
            "webp"         => "webp",
            "avif"         => "webp",   // no AVIF encoder — fall back to WebP
            "png"          => "png",
            "jpg" or "jpeg"=> "jpeg",
            _              => null      // keep original
        };

        var cacheKey = $"img|{imagePath}|{width}|{quality}|{outputFormat}";

        if (_cache.TryGetValue(cacheKey, out (byte[] bytes, string mime) cached))
            return File(cached.bytes, cached.mime);

        try
        {
            var ext = Path.GetExtension(physicalPath).TrimStart('.').ToLowerInvariant();
            var source = await System.IO.File.ReadAllBytesAsync(physicalPath);
            var result = ImageResizer.Convert(source, width, quality, outputFormat ?? ext);
            if (result == null)
                return NotFound();

            var (bytes, mimeType) = result.Value;

            _cache.Set(cacheKey, (bytes, mimeType), new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = CacheDuration,
                Size = bytes.Length
            });

            return File(bytes, mimeType);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to process image: {Path}", imagePath);
            return NotFound();
        }
    }
}
