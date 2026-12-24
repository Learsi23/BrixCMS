using SkiaSharp;

namespace BrixCMS.Open.Controllers;

/// <summary>Decodes, shrinks and re-encodes an image for <see cref="ImageController"/>.</summary>
public static class ImageResizer
{
    // A tiny file can declare enormous dimensions; refuse before allocating memory for the pixels.
    private const long MaxPixels = 100_000_000;

    /// <summary>
    /// Returns the converted image, or null when the data is not an image this can read.
    /// Never enlarges. Formats other than "webp" and "png" come out as JPEG.
    /// </summary>
    public static (byte[] Bytes, string MimeType)? Convert(byte[] source, int? width, int quality, string format)
    {
        using var data = SKData.CreateCopy(source);
        using var codec = SKCodec.Create(data);
        if (codec == null || (long)codec.Info.Width * codec.Info.Height > MaxPixels)
            return null;

        using var decoded = SKBitmap.Decode(codec);
        if (decoded == null) return null;

        // Re-encoding drops EXIF, so a phone photo's rotation has to be applied to the pixels.
        var origin = codec.EncodedOrigin;
        var swapsSides = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop
            or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var fullWidth  = swapsSides ? decoded.Height : decoded.Width;
        var fullHeight = swapsSides ? decoded.Width : decoded.Height;

        var scale = width is { } w && w < fullWidth ? (float)w / fullWidth : 1f;
        var outWidth  = Math.Max(1, (int)Math.Round(fullWidth * scale));
        var outHeight = Math.Max(1, (int)Math.Round(fullHeight * scale));

        var (encoded, mimeType) = format switch
        {
            "webp" => (SKEncodedImageFormat.Webp, "image/webp"),
            "png"  => (SKEncodedImageFormat.Png, "image/png"),
            _      => (SKEncodedImageFormat.Jpeg, "image/jpeg"),
        };

        using var surface = SKSurface.Create(new SKImageInfo(outWidth, outHeight, SKColorType.Rgba8888, SKAlphaType.Premul));
        if (surface == null) return null;

        var canvas = surface.Canvas;
        canvas.Clear(encoded == SKEncodedImageFormat.Jpeg ? SKColors.White : SKColors.Transparent);
        canvas.Scale((float)outWidth / fullWidth, (float)outHeight / fullHeight);
        canvas.Concat(OrientationMatrix(origin, decoded.Width, decoded.Height));

        using var image = SKImage.FromBitmap(decoded);
        canvas.DrawImage(image, 0, 0, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));

        using var snapshot = surface.Snapshot();
        using var output = snapshot.Encode(encoded, quality);
        return output == null ? null : (output.ToArray(), mimeType);
    }

    // Maps stored pixels to how the photo should be seen, for the eight EXIF orientations.
    private static SKMatrix OrientationMatrix(SKEncodedOrigin origin, float w, float h) => origin switch
    {
        SKEncodedOrigin.TopRight    => new SKMatrix(-1, 0, w, 0, 1, 0, 0, 0, 1),
        SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, w, 0, -1, h, 0, 0, 1),
        SKEncodedOrigin.BottomLeft  => new SKMatrix(1, 0, 0, 0, -1, h, 0, 0, 1),
        SKEncodedOrigin.LeftTop     => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightTop    => new SKMatrix(0, -1, h, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, h, -1, 0, w, 0, 0, 1),
        SKEncodedOrigin.LeftBottom  => new SKMatrix(0, 1, 0, -1, 0, w, 0, 0, 1),
        _                           => SKMatrix.Identity,
    };
}
