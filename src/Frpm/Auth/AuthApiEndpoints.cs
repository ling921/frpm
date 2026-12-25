using Frpm.Data;
using Frpm.Domain.Entities;
using Frpm.Infrastructure.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace Frpm.Auth;

internal static class AuthApiEndpoints
{
    public const string MustChangePasswordClaim = "frpm:must_change_password";
    public const string SessionVersionClaim = "frpm:session_version";

    public sealed record LoginRequest(string UserName, string Password, bool RememberMe = true);
    public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);
    public sealed record AuthUserResponse(string Id, string UserName, bool MustChangePassword);

    public static IEndpointRouteBuilder MapAuthApi(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/auth");

        group.MapGet("/me", async (
            HttpContext context,
            IDbContextFactory<ApplicationDbContext> dbFactory,
            CancellationToken ct) =>
        {
            var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(userId))
            {
                return Results.Unauthorized();
            }

            await using var db = await dbFactory.CreateDbContextAsync(ct);
            var user = await db.UserAccounts.AsNoTracking().SingleOrDefaultAsync(x => x.Id == userId, ct);
            if (user is null)
            {
                await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                return Results.Unauthorized();
            }

            return Results.Ok(new AuthUserResponse(user.Id, user.UserName, user.MustChangePassword));
        }).AllowAnonymous();

        group.MapPost("/login", async (
            HttpContext context,
            LoginRequest request,
            IDbContextFactory<ApplicationDbContext> dbFactory,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.UserName) || string.IsNullOrEmpty(request.Password))
            {
                return Results.BadRequest(new { message = "请输入用户名和密码。" });
            }

            await using var db = await dbFactory.CreateDbContextAsync(ct);
            var normalized = request.UserName.Trim().ToUpperInvariant();
            var user = await db.UserAccounts.SingleOrDefaultAsync(x => x.NormalizedUserName == normalized, ct);
            if (user is null || string.IsNullOrWhiteSpace(user.PasswordHash))
            {
                return Results.Json(new { message = "用户名或密码错误。" }, statusCode: StatusCodes.Status401Unauthorized);
            }

            var verification = PasswordHashUtility.VerifyPassword(user.PasswordHash, request.Password);
            if (verification == PasswordVerificationOutcome.Failed)
            {
                return Results.Json(new { message = "用户名或密码错误。" }, statusCode: StatusCodes.Status401Unauthorized);
            }

            if (verification == PasswordVerificationOutcome.SuccessRehashNeeded)
            {
                user.PasswordHash = PasswordHashUtility.HashPassword(request.Password);
                user.UpdatedAt = DateTimeOffset.UtcNow;
                await db.SaveChangesAsync(ct);
            }

            await SignInAsync(context, user, request.RememberMe);
            return Results.Ok(new AuthUserResponse(user.Id, user.UserName, user.MustChangePassword));
        }).AllowAnonymous();

        group.MapPost("/logout", async (HttpContext context) =>
        {
            await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Results.NoContent();
        }).AllowAnonymous();

        group.MapPost("/change-password", async (
            HttpContext context,
            ChangePasswordRequest request,
            IDbContextFactory<ApplicationDbContext> dbFactory,
            CancellationToken ct) =>
        {
            var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(userId))
            {
                return Results.Unauthorized();
            }

            if (string.IsNullOrEmpty(request.CurrentPassword))
            {
                return Results.BadRequest(new { message = "请输入当前密码。" });
            }

            if (string.IsNullOrWhiteSpace(request.NewPassword) || request.NewPassword.Length < 8)
            {
                return Results.BadRequest(new { message = "新密码长度不能少于 8 位。" });
            }

            if (request.CurrentPassword == request.NewPassword)
            {
                return Results.BadRequest(new { message = "新密码不能与当前密码相同。" });
            }

            await using var db = await dbFactory.CreateDbContextAsync(ct);
            var user = await db.UserAccounts.SingleOrDefaultAsync(x => x.Id == userId, ct);
            if (user is null)
            {
                return Results.Unauthorized();
            }

            if (PasswordHashUtility.VerifyPassword(user.PasswordHash, request.CurrentPassword) == PasswordVerificationOutcome.Failed)
            {
                return Results.BadRequest(new { message = "当前密码不正确。" });
            }

            user.PasswordHash = PasswordHashUtility.HashPassword(request.NewPassword);
            user.MustChangePassword = false;
            user.SessionVersion++;
            user.UpdatedAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(ct);

            await SignInAsync(context, user, isPersistent: true);
            return Results.Ok(new AuthUserResponse(user.Id, user.UserName, user.MustChangePassword));
        }).RequireAuthorization();

        return endpoints;
    }

    public static async Task ValidateCookiePrincipalAsync(CookieValidatePrincipalContext context)
    {
        var userId = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
        var versionRaw = context.Principal?.FindFirstValue(SessionVersionClaim);
        if (string.IsNullOrWhiteSpace(userId) || !int.TryParse(versionRaw, out var claimedVersion))
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return;
        }

        var dbFactory = context.HttpContext.RequestServices.GetRequiredService<IDbContextFactory<ApplicationDbContext>>();
        await using var db = await dbFactory.CreateDbContextAsync(context.HttpContext.RequestAborted);
        var user = await db.UserAccounts.AsNoTracking()
            .Where(x => x.Id == userId)
            .Select(x => new { x.SessionVersion })
            .SingleOrDefaultAsync(context.HttpContext.RequestAborted);

        if (user is null || user.SessionVersion != claimedVersion)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        }
    }

    private static Task SignInAsync(HttpContext context, UserAccount user, bool isPersistent)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id),
            new(ClaimTypes.Name, user.UserName),
            new(SessionVersionClaim, user.SessionVersion.ToString()),
            new(MustChangePasswordClaim, user.MustChangePassword.ToString())
        };
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
        return context.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            new AuthenticationProperties
            {
                IsPersistent = isPersistent,
                AllowRefresh = true,
                ExpiresUtc = isPersistent ? DateTimeOffset.UtcNow.AddDays(14) : DateTimeOffset.UtcNow.AddHours(12)
            });
    }
}
