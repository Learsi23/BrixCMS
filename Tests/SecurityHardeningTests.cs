using BrixCMS.Open.Areas.Manager.Controllers;
using BrixCMS.Open.Controllers;
using BrixCMS.Open.Extensions;
using BrixCMS.Open.Extensions.Authorization;
using BrixCMS.Open.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.AspNetCore.Mvc.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SkiaSharp;
using System.Reflection;

namespace BrixCMS.Open.Tests;

public class SecurityHardeningTests
{
    [Theory]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ&t=5", "https://www.youtube.com/embed/dQw4w9WgXcQ?rel=0")]
    [InlineData("https://youtu.be/dQw4w9WgXcQ?si=abc", "https://www.youtube.com/embed/dQw4w9WgXcQ?rel=0")]
    [InlineData("https://www.youtube.com/embed/dQw4w9WgXcQ", "https://www.youtube.com/embed/dQw4w9WgXcQ?rel=0")]
    [InlineData("youtube.com/shorts/dQw4w9WgXcQ", "https://www.youtube.com/embed/dQw4w9WgXcQ?rel=0")]
    [InlineData("https://vimeo.com/76979871", "https://player.vimeo.com/video/76979871?title=0&byline=0")]
    [InlineData("https://vimeo.com/76979871/8272103f6e", "https://player.vimeo.com/video/76979871?title=0&byline=0&h=8272103f6e")]
    public void VideoEmbed_AcceptsKnownHosts(string url, string expected) =>
        Assert.Equal(expected, VideoEmbed.GetUrl(url));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("javascript:alert(1)")]
    [InlineData("https://www.youtube.com/")]
    [InlineData("javascript:alert(1)//youtube.com/watch?v=dQw4w9WgXcQ")]
    [InlineData("javascript://youtu.be/dQw4w9WgXcQ%0aalert(1)")]
    [InlineData("data:text/html,<script>alert(1)</script>")]
    [InlineData("https://evil.example/youtube.com/watch?v=dQw4w9WgXcQ")]
    [InlineData("https://youtube.com.evil.example/watch?v=dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/watch?v=x\" onload=\"alert(1)")]
    public void VideoEmbed_RejectsEverythingElse(string? url) =>
        Assert.Equal("", VideoEmbed.GetUrl(url));

    [Fact]
    public void InitialOwner_GetsARandomPasswordThatMustBeChanged()
    {
        var first = AdminAuthService.CreateInitialOwner("a@example.com", out var password1);
        AdminAuthService.CreateInitialOwner("a@example.com", out var password2);

        Assert.NotEqual(password1, password2);
        Assert.True(password1.Length >= 20);
        Assert.True(first.MustChangePassword);
        Assert.True(AdminAuthService.VerifyPassword(password1, first.PasswordHash, first.PasswordSalt));
        Assert.False(AdminAuthService.VerifyPassword(AdminAuthService.DefaultPassword, first.PasswordHash, first.PasswordSalt));
    }

    [Fact]
    public void AddBrixCms_ProtectsTheManagerArea()
    {
        var services = new ServiceCollection();
        services.AddControllersWithViews();
        services.AddBrixCms(new ConfigurationBuilder().Build());

        using var provider = services.BuildServiceProvider();
        var conventions = provider.GetRequiredService<IOptions<MvcOptions>>().Value.Conventions;

        var controller = new ControllerModel(typeof(ManagerController).GetTypeInfo(), Array.Empty<object>());
        controller.RouteValues["area"] = "Manager";
        var application = new ApplicationModel();
        application.Controllers.Add(controller);
        foreach (var convention in conventions) convention.Apply(application);

        Assert.Contains(controller.Filters, f => f is AuthorizeFilter);
    }

    [Fact]
    public void EveryManagerController_StatesWhoMayUseIt()
    {
        var controllers = typeof(ManagerController).Assembly.GetTypes()
            .Where(t => typeof(Controller).IsAssignableFrom(t) && !t.IsAbstract)
            .Where(t => t.GetCustomAttributes(typeof(AreaAttribute), true).Cast<AreaAttribute>().Any(a => a.RouteValue == "Manager"))
            .ToList();

        Assert.NotEmpty(controllers);
        Assert.All(controllers, t => Assert.True(
            t.IsDefined(typeof(AuthorizeAttribute), true) || t == typeof(LoginController), t.Name));
    }

    [Theory]
    [InlineData(typeof(ManagerController))]
    [InlineData(typeof(PageVersionsController))]
    public void PageControllers_NeedThePagesPermission(Type controller)
    {
        var attribute = Assert.Single(controller.GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>());
        Assert.Equal(AdminAuthorizationPolicies.Permission("pages"), attribute.Policy);
        Assert.Contains("pages", AdminAuthorizationPolicies.PermissionCatalog);
    }

    [Theory]
    [InlineData("webp", "image/webp")]
    [InlineData("png", "image/png")]
    [InlineData("jpeg", "image/jpeg")]
    [InlineData("gif", "image/jpeg")]
    public void ImageResizer_ShrinksAndConverts(string format, string mimeType)
    {
        var result = ImageResizer.Convert(Png(400, 200), 100, 80, format);

        Assert.NotNull(result);
        Assert.Equal(mimeType, result.Value.MimeType);
        using var image = SKBitmap.Decode(result.Value.Bytes);
        Assert.Equal((100, 50), (image.Width, image.Height));
    }

    [Fact]
    public void ImageResizer_NeverEnlarges_AndRejectsNonImages()
    {
        using var image = SKBitmap.Decode(ImageResizer.Convert(Png(40, 20), 4000, 80, "png")!.Value.Bytes);
        Assert.Equal(40, image.Width);
        Assert.Null(ImageResizer.Convert("not an image"u8.ToArray(), 100, 80, "png"));
    }

    [Fact]
    public void ImageResizer_AppliesExifRotation()
    {
        // 40x20, left half red and right half blue, tagged "rotate 90 degrees clockwise to view".
        using var bitmap = new SKBitmap(40, 20);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.Blue);
            using var red = new SKPaint { Color = SKColors.Red };
            canvas.DrawRect(0, 0, 20, 20, red);
        }
        using var jpeg = bitmap.Encode(SKEncodedImageFormat.Jpeg, 95);
        byte[] exif =
        [
            0xFF, 0xE1, 0x00, 0x22, (byte)'E', (byte)'x', (byte)'i', (byte)'f', 0, 0,
            (byte)'M', (byte)'M', 0, 42, 0, 0, 0, 8, 0, 1,
            0x01, 0x12, 0, 3, 0, 0, 0, 1, 0, 6, 0, 0, 0, 0, 0, 0,
        ];
        var raw = jpeg.ToArray();
        byte[] tagged = [.. raw[..2], .. exif, .. raw[2..]];

        using var result = SKBitmap.Decode(ImageResizer.Convert(tagged, null, 90, "png")!.Value.Bytes);

        Assert.Equal((20, 40), (result.Width, result.Height));
        Assert.True(result.GetPixel(10, 5).Red > 200, "the left side must end up on top");
        Assert.True(result.GetPixel(10, 35).Blue > 200, "the right side must end up at the bottom");
    }

    [Fact]
    public void PlaceholderKey_IsNotRewrittenByTheTemplateEngine()
    {
        // template.json replaces this text everywhere, so it may only appear whole in appsettings.json.
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "BrixCMS.Open.Templates.csproj"))) root = root.Parent;
        Assert.NotNull(root);

        var source = File.ReadAllText(Path.Combine(root.FullName, "BrixCMS.Open", "Services", "EncryptionService.cs"));
        Assert.DoesNotContain(EncryptionService.PlaceholderKey, source);
        Assert.Contains(EncryptionService.PlaceholderKey,
            File.ReadAllText(Path.Combine(root.FullName, "BrixCMS.Open", "appsettings.json")));
    }

    private static byte[] Png(int width, int height)
    {
        using var bitmap = new SKBitmap(width, height);
        bitmap.Erase(SKColors.Green);
        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }
}
