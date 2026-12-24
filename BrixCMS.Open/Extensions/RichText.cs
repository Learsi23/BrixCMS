using Ganss.Xss;
using Microsoft.AspNetCore.Html;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Web;

namespace BrixCMS.Open.Extensions;

/// <summary>
/// Renders inline color markup: [text]{#hex} → &lt;span style="color:#hex"&gt;text&lt;/span&gt;
/// Usage in seeder/fields: "Din infrastruktur, [dina regler.]{#5B6EF5}"
/// Usage in views: @RichText.Render(Model.Title?.Value)
/// Also the single place where editor-supplied HTML, URLs and attributes are made safe to render —
/// block views must go through <see cref="Html"/> instead of Html.Raw.
/// </summary>
public static class RichText
{
    private static readonly Regex ColorSpan =
        new(@"\[([^\]]+)\]\{([^}]+)\}", RegexOptions.Compiled);

    // Configured once, then shared: HtmlSanitizer is safe for concurrent Sanitize calls.
    private static readonly HtmlSanitizer Sanitizer = CreateSanitizer();

    private static readonly Regex SafeAttributeName =
        new(@"^(data|aria)-[a-z0-9_.\-]+$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static IHtmlContent Render(string? input)
    {
        if (string.IsNullOrEmpty(input))
            return HtmlString.Empty;

        var result = ColorSpan.Replace(
            HttpUtility.HtmlEncode(input),
            m => $"<span style=\"color:{HttpUtility.HtmlEncode(m.Groups[2].Value)}\">{m.Groups[1].Value}</span>"
        );

        return new HtmlString(result);
    }

    /// <summary>
    /// Processes [text]{#hex} markers on raw HTML content without HTML-encoding the input.
    /// The result is NOT safe to render as-is — pass it through <see cref="Html"/> or <see cref="Sanitize"/>.
    /// </summary>
    public static string ApplyColors(string? input)
    {
        if (string.IsNullOrEmpty(input)) return string.Empty;
        return ColorSpan.Replace(input,
            m => $"<span style=\"color:{HttpUtility.HtmlEncode(m.Groups[2].Value)}\">{m.Groups[1].Value}</span>");
    }

    /// <summary>
    /// Removes scripts, event-handler attributes and script-capable URLs from editor-supplied HTML,
    /// keeping formatting (common tags, class, style, links, images).
    /// </summary>
    public static string Sanitize(string? html) =>
        string.IsNullOrEmpty(html) ? string.Empty : Sanitizer.Sanitize(html);

    /// <summary>
    /// Renders an HTML-capable content field: applies [text]{#hex} color markers, then sanitizes.
    /// Use this instead of Html.Raw for any value an admin can type.
    /// </summary>
    public static IHtmlContent Html(string? html) =>
        new HtmlString(Sanitize(ApplyColors(html)));

    /// <summary>Returns the URL, or "#" when it is empty or its scheme can run script.</summary>
    public static string SafeUrl(string? url) =>
        string.IsNullOrWhiteSpace(url) || IsScriptUrl(url) ? "#" : url;

    /// <summary>True for javascript:, vbscript: and data: URLs.</summary>
    public static bool IsScriptUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return false;

        // Browsers ignore whitespace/control characters inside the scheme ("java\tscript:").
        var compact = new string(url.Where(c => !char.IsWhiteSpace(c) && !char.IsControl(c)).ToArray())
            .ToLowerInvariant();
        return compact.StartsWith("javascript:") || compact.StartsWith("vbscript:") || compact.StartsWith("data:");
    }

    /// <summary>
    /// Builds ` name="value"` pairs from an editor-supplied JSON object (e.g. {"data-aos":"fade"}).
    /// Only data-* and aria-* names are kept — never on* handlers, src or href — and every value
    /// is attribute-encoded.
    /// </summary>
    public static IHtmlContent DataAttributes(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return HtmlString.Empty;

        Dictionary<string, string>? pairs;
        try { pairs = JsonSerializer.Deserialize<Dictionary<string, string>>(json); }
        catch { return HtmlString.Empty; }
        if (pairs == null) return HtmlString.Empty;

        var sb = new StringBuilder();
        foreach (var (name, value) in pairs)
        {
            if (!SafeAttributeName.IsMatch(name)) continue;
            sb.Append(' ').Append(name).Append("=\"").Append(HtmlEncoder.Default.Encode(value ?? "")).Append('"');
        }
        return new HtmlString(sb.ToString());
    }

    private static HtmlSanitizer CreateSanitizer()
    {
        var sanitizer = new HtmlSanitizer();
        sanitizer.AllowedAttributes.Add("class");
        sanitizer.AllowedSchemes.Add("mailto");
        sanitizer.AllowedSchemes.Add("tel");
        return sanitizer;
    }
}
