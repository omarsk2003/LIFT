using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;

internal sealed class FixtureEnvironment : IWebHostEnvironment
{
    public string ApplicationName { get; set; } = "SyntheticResumeChecks";
    public string EnvironmentName { get; set; } = "Testing";
    public string ContentRootPath { get; set; } = Path.GetFullPath("LIFT");
    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    public string WebRootPath { get; set; } = "";
    public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
}
