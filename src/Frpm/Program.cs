using Frpm.Abstractions.Services;
using Frpm.Api;
using Frpm.Application;
using Frpm.Auth;
using Frpm.Generated;
using Ling.RemoteServices.AspNetCore;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.Hosting.WindowsServices;

var resetAdminPassword = args.Any(argument => string.Equals(argument, "--reset-admin-password", StringComparison.OrdinalIgnoreCase));
var serviceMode = OperatingSystem.IsWindows() && WindowsServiceHelpers.IsWindowsService();
var useWindowsInstallationDataDirectory = OperatingSystem.IsWindows() && (serviceMode || resetAdminPassword);

if (useWindowsInstallationDataDirectory)
{
    var serviceDataDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        "FRPM");
    Directory.CreateDirectory(serviceDataDirectory);
    Directory.SetCurrentDirectory(serviceDataDirectory);
}

var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args.Where(argument => !string.Equals(argument, "--reset-admin-password", StringComparison.OrdinalIgnoreCase)).ToArray(),
    ContentRootPath = useWindowsInstallationDataDirectory ? AppContext.BaseDirectory : null
});

if (useWindowsInstallationDataDirectory)
{
    builder.Host.UseWindowsService();
    builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
    {
        ["Urls"] = "http://127.0.0.1:18180"
    });
    builder.Configuration.AddJsonFile(
        Path.Combine(Directory.GetCurrentDirectory(), "appsettings.json"),
        optional: true,
        reloadOnChange: true)
        .AddJsonFile(
            Path.Combine(Directory.GetCurrentDirectory(), "appsettings.Production.json"),
            optional: true,
            reloadOnChange: true);
}

builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.AddDebug();

builder.Services.AddFrpmApplication(builder.Configuration);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUserIdentity, WebUserIdentity>();
builder.Services.AddRemoteServices();
builder.Services.AddHealthChecks();

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "frpm.session";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.SlidingExpiration = true;
        options.ExpireTimeSpan = TimeSpan.FromDays(14);
        options.Events = new CookieAuthenticationEvents
        {
            OnValidatePrincipal = AuthApiEndpoints.ValidateCookiePrincipalAsync,
            OnRedirectToLogin = context =>
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            },
            OnRedirectToAccessDenied = context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return Task.CompletedTask;
            }
        };
    });
builder.Services.AddAuthorization();

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    await app.Services.InitializeFrpmDatabaseAsync();
    var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("AdminAccountSeeder");
    await AdminAccountSeeder.SeedAsync(scope.ServiceProvider, logger);

    if (resetAdminPassword)
    {
        var temporaryPassword = await AdminAccountSeeder.ResetPasswordAsync(scope.ServiceProvider, logger);
        Console.WriteLine($"FRPM administrator password reset. Username: {AdminAccountSeeder.UserName}; Temporary password: {temporaryPassword}");
        return;
    }
}

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

static void ApplyStaticCacheHeaders(Microsoft.AspNetCore.StaticFiles.StaticFileResponseContext ctx)
{
    var path = ctx.Context.Request.Path.Value ?? string.Empty;
    if (path.StartsWith("/assets/", StringComparison.OrdinalIgnoreCase))
    {
        ctx.Context.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
    }
    else if (ctx.File.Name.EndsWith(".html", StringComparison.OrdinalIgnoreCase)
        || string.Equals(path, "/", StringComparison.Ordinal))
    {
        ctx.Context.Response.Headers.CacheControl = "no-cache, no-store, must-revalidate";
        ctx.Context.Response.Headers.Pragma = "no-cache";
        ctx.Context.Response.Headers.Expires = "0";
    }
}

app.UseDefaultFiles();
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ApplyStaticCacheHeaders
});

app.UseAuthentication();
app.UseAuthorization();

app.Use(async (context, next) =>
{
    var mustChangePassword = context.User.HasClaim(
        AuthApiEndpoints.MustChangePasswordClaim,
        bool.TrueString);
    var path = context.Request.Path;

    if (mustChangePassword
        && path.StartsWithSegments("/api")
        && !path.StartsWithSegments("/api/auth"))
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        await context.Response.WriteAsJsonAsync(new
        {
            code = "must_change_password",
            message = "首次登录或密码重置后，必须先修改管理员密码。"
        });
        return;
    }

    await next();
});

app.MapAuthApi();
app.MapRemoteServices(services =>
{
    services.For<ICliPackageService>()
        .Operation(nameof(ICliPackageService.UploadAsync))
        .DisableAntiforgery();
});
app.MapFrpmApi();
app.MapHealthChecks("/health");

// SPA fallback for client-side routes (non-/api, non-/oauth, non-/health)
app.MapFallbackToFile("index.html", new StaticFileOptions
{
    OnPrepareResponse = ApplyStaticCacheHeaders
});

app.Run();
