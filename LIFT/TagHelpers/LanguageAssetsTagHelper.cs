using Microsoft.AspNetCore.Razor.TagHelpers;

namespace LIFT.TagHelpers;

// Also covers standalone Razor pages that deliberately do not use a layout.
[HtmlTargetElement("head")]
public sealed class LanguageAssetsTagHelper : TagHelper
{
    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.PostContent.AppendHtml("<link rel=\"stylesheet\" href=\"/Shared/CSS/language.css?v=29\"><script src=\"/Shared/JS/language.js?v=29\"></script>");
    }
}
