using BrixCMS.Open.Extensions;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Razor.TagHelpers;
using System.Net;
using System.Text.Encodings.Web;

namespace BrixCMS.Open.TagHelpers;

/// <summary>
/// Replaces script-capable link URLs (javascript:, vbscript:, data:) with "#" on every &lt;a href&gt;
/// in the public views, where block, navbar and footer links come straight from admin-editable
/// fields. Runs last so it also sees hrefs produced by other tag helpers.
/// </summary>
[HtmlTargetElement("a", Attributes = "href")]
public sealed class SafeHrefTagHelper : TagHelper
{
    public override int Order => int.MaxValue;

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        if (!output.Attributes.TryGetAttribute("href", out var href)) return;

        var value = href.Value switch
        {
            null             => null,
            string s         => s,
            IHtmlContent html => Decode(html),
            var other        => other.ToString(),
        };

        if (RichText.IsScriptUrl(value))
            output.Attributes.SetAttribute("href", "#");
    }

    // The value arrives HTML-encoded; decode it the way the browser will before judging the scheme
    // ("java&#x9;script:" is still javascript: to a browser).
    private static string Decode(IHtmlContent html)
    {
        using var writer = new StringWriter();
        html.WriteTo(writer, HtmlEncoder.Default);
        return WebUtility.HtmlDecode(writer.ToString());
    }
}
