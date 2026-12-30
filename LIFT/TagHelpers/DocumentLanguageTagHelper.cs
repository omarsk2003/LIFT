using LIFT.Services;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace LIFT.TagHelpers;

[HtmlTargetElement("html")]
public sealed class DocumentLanguageTagHelper : TagHelper
{
    [ViewContext, HtmlAttributeNotBound] public ViewContext ViewContext { get; set; } = null!;
    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        var language = SiteText.Language(ViewContext.HttpContext);
        output.Attributes.SetAttribute("lang", language);
        output.Attributes.SetAttribute("dir", language == "ar" ? "rtl" : "ltr");
    }
}
