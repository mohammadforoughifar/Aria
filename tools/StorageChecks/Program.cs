using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using Northwind.Api.Middleware;
using Northwind.Api.Storage;
using Northwind.Core.Services.Common;
using Northwind.Core.Services.Security;
using System.Security.Claims;
using System.Text;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static async Task<(int Status, string Body)> RunMiddleware(Func<Task> request)
{
    var context = new DefaultHttpContext();
    context.Request.Path = "/api/v1/admin/files";
    context.Response.Body = new MemoryStream();
    var middleware = new ApiExceptionMiddleware(_ => request(), NullLogger<ApiExceptionMiddleware>.Instance);
    await middleware.InvokeAsync(context);
    context.Response.Body.Position = 0;
    return (context.Response.StatusCode, await new StreamReader(context.Response.Body).ReadToEndAsync());
}

var current = new CurrentUser(new HttpContextAccessor());
var auth = await RunMiddleware(() => { current.RequireId(); return Task.CompletedTask; });
Check(auth.Status == 401 && auth.Body.Contains("unauthorized"), "Missing identity should return a safe 401");

var privatePath = @"C:\private\site\wwwroot\files\logo.png";
var osFailure = await RunMiddleware(() => throw new UnauthorizedAccessException("Access to the path '" + privatePath + "' is denied."));
Check(osFailure.Status == 500 && osFailure.Body.Contains("server_access_denied"), "OS permission failure must be a server error");
Check(!osFailure.Body.Contains(privatePath) && !osFailure.Body.Contains("Access to the path"), "Response leaked internal file path");

var generic = await RunMiddleware(() => throw new InvalidOperationException("secret server detail"));
Check(generic.Status == 500 && !generic.Body.Contains("secret server detail"), "Generic error leaked internals");

var temp = Path.Combine(Path.GetTempPath(), "aria-storage-check-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(temp);
try
{
    var env = new CheckEnvironment { ContentRootPath = temp };
    var storage = new FileStorage(env);
    var png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+/aE4AAAAASUVORK5CYII=");
    var stored = await storage.SaveAsync(new MemoryStream(png), "logo.png", "image/png", png.Length);
    Check(stored.Url.StartsWith("/files/") && File.Exists(Path.Combine(storage.RootPath, stored.FileName)), "Normal upload failed");
    if (!OperatingSystem.IsWindows())
    {
        var old = File.GetUnixFileMode(storage.RootPath);
        try
        {
            File.SetUnixFileMode(storage.RootPath, UnixFileMode.UserRead | UnixFileMode.UserExecute);
            var denied = await RunMiddleware(async () => await storage.SaveAsync(new MemoryStream(png), "logo.png", "image/png", png.Length));
            Check(denied.Status == 500 && denied.Body.Contains("server_access_denied"), "Real denied file upload must return safe 500");
            Check(!denied.Body.Contains(storage.RootPath), "Real denied upload leaked storage path");
        }
        finally { File.SetUnixFileMode(storage.RootPath, old); }
    }
}
finally { Directory.Delete(temp, true); }

Console.WriteLine("PASS: authentication 401, normal upload, denied storage 500 without path, generic 500 without internals");

sealed class CheckEnvironment : IWebHostEnvironment
{
    public string ApplicationName { get; set; } = "StorageChecks";
    public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    public string WebRootPath { get; set; } = "";
    public string EnvironmentName { get; set; } = "Development";
    public string ContentRootPath { get; set; } = "";
    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
}
