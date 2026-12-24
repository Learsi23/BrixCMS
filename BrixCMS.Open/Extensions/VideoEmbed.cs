using System.Text.RegularExpressions;
using Microsoft.AspNetCore.WebUtilities;

namespace BrixCMS.Open.Extensions;

/// <summary>
/// Turns the video link an editor typed into an iframe address on a known video host. The result is
/// rebuilt from the video id, so nothing else from the link (javascript: or data: URLs, other sites)
/// can reach the iframe.
/// </summary>
public static class VideoEmbed
{
    private static readonly Regex YouTubeId = new(@"^[A-Za-z0-9_-]{6,20}$", RegexOptions.Compiled);
    private static readonly Regex VimeoId   = new(@"^[0-9]{4,15}$", RegexOptions.Compiled);
    private static readonly Regex VimeoHash = new(@"^[A-Za-z0-9]{6,40}$", RegexOptions.Compiled);

    /// <summary>Returns the embed address, or "" when the link is not a YouTube or Vimeo video.</summary>
    public static string GetUrl(string? url)
    {
        url = url?.Trim();
        if (string.IsNullOrEmpty(url)) return "";
        if (url.StartsWith("//")) url = "https:" + url;
        else if (!url.Contains("://")) url = "https://" + url;

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("https" or "http"))
            return "";

        var host = uri.Host.ToLowerInvariant();
        if (host.StartsWith("www.")) host = host[4..];
        var parts = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var query = QueryHelpers.ParseQuery(uri.Query);
        string Query(string name) => query.TryGetValue(name, out var value) ? value.ToString() : "";

        switch (host)
        {
            case "youtu.be":
                return YouTube(parts.FirstOrDefault());

            case "youtube.com" or "m.youtube.com" or "youtube-nocookie.com":
                return parts is ["embed" or "shorts" or "live", var id, ..]
                    ? YouTube(id)
                    : YouTube(Query("v"));

            case "vimeo.com" or "player.vimeo.com":
                var index = Array.FindIndex(parts, p => VimeoId.IsMatch(p));
                if (index < 0) return "";
                // Unlisted videos carry a hash: vimeo.com/{id}/{hash} or player.vimeo.com/video/{id}?h={hash}
                var hash = index + 1 < parts.Length ? parts[index + 1] : Query("h");
                var suffix = VimeoHash.IsMatch(hash) ? $"&h={hash}" : "";
                return $"https://player.vimeo.com/video/{parts[index]}?title=0&byline=0{suffix}";

            default:
                return "";
        }
    }

    private static string YouTube(string? id) =>
        id != null && YouTubeId.IsMatch(id) ? $"https://www.youtube.com/embed/{id}?rel=0" : "";
}
