using LIFT.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace LIFT.Infrastructure;

public sealed class LocalizedUiResultFilter(SiteText text) : IAsyncResultFilter
{
    public async Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
    {
        var language = SiteText.Language(context.HttpContext);
        if (context.Result is ViewResult view)
        {
            foreach (var pair in view.ViewData.ModelState)
            {
                var entry = pair.Value;
                var errors = entry.Errors.ToArray();
                entry.Errors.Clear();
                foreach (var error in errors)
                {
                    var message = error.ErrorMessage;
                    var field = pair.Key.Split('.').Last();
                    if (!string.IsNullOrEmpty(field) && !string.IsNullOrEmpty(message))
                    {
                        var label = text.Translate(field, language);
                        message = System.Text.RegularExpressions.Regex.Replace(message, @"\b" + System.Text.RegularExpressions.Regex.Escape(field) + @"\b", _ => label);
                    }
                    entry.Errors.Add(string.IsNullOrEmpty(message) ? error : new ModelError(text.Translate(message, language)));
                }
            }
            if (context.Controller is Controller controller)
                foreach (var key in new[] { "Success", "Error", "GoogleError" })
                    if (controller.TempData.Peek(key) is string value) controller.TempData[key] = text.Translate(value, language);
        }
        await next();
    }
}
