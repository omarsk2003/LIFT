using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.IO;
using LIFT.Controllers;
using LIFT.Models;
using LIFT.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.FileProviders;
var builder=WebApplication.CreateBuilder(new WebApplicationOptions { Args=args, ApplicationName=typeof(PublicController).Assembly.GetName().Name });
builder.Logging.ClearProviders();
builder.Services.AddControllersWithViews().AddApplicationPart(typeof(PublicController).Assembly).AddApplicationPart(typeof(PreviewAccountController).Assembly);
builder.Services.AddAuthentication().AddCookie();
builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
builder.Services.AddScoped<IPublicContactService,PreviewContactService>();
var app=builder.Build();
app.Use(async(context,next)=>{if(context.Request.Method!="GET"){context.Response.StatusCode=405;return;}await next();});
app.UseStaticFiles(new StaticFileOptions { FileProvider=new PhysicalFileProvider(Path.GetFullPath("LIFT/wwwroot")) });
app.UseRouting();app.MapControllerRoute("default","{controller=Public}/{action=Landing}/{id?}");app.Run();
sealed class PreviewContactService:IPublicContactService { public Task SaveAsync(ContactForm form,CancellationToken cancellationToken)=>throw new InvalidOperationException("Visual preview is read-only."); }


public sealed class PreviewAccountController:Microsoft.AspNetCore.Mvc.Controller {
[Microsoft.AspNetCore.Mvc.HttpGet("/Account/Login")] public Microsoft.AspNetCore.Mvc.IActionResult LoginPreview()=>View("~/Views/Account/Login.cshtml",new LoginForm());
[Microsoft.AspNetCore.Mvc.HttpGet("/Account/Register")] public Microsoft.AspNetCore.Mvc.IActionResult RegisterPreview()=>View("~/Views/Account/Register.cshtml",new RegisterForm());
}
