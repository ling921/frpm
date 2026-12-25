using Frpm.Data;
using Frpm.Domain.Entities;
using Frpm.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;

namespace Frpm.Auth;

internal static class AdminAccountSeeder
{
    public const string UserName = "admin";
    public const string DefaultPassword = "Frpm@123";

    public static async Task SeedAsync(IServiceProvider services, ILogger logger, CancellationToken ct = default)
    {
        var factory = services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>();
        await using var db = await factory.CreateDbContextAsync(ct);

        if (await db.UserAccounts.AnyAsync(x => x.PasswordHash != null, ct))
        {
            return;
        }

        var normalized = UserName.ToUpperInvariant();
        if (await db.UserAccounts.AnyAsync(x => x.NormalizedUserName == normalized, ct))
        {
            return;
        }

        db.UserAccounts.Add(new UserAccount
        {
            UserName = UserName,
            NormalizedUserName = normalized,
            PasswordHash = PasswordHashUtility.HashPassword(DefaultPassword),
            MustChangePassword = true,
            SessionVersion = 1,
            UpdatedAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync(ct);

        logger.LogWarning(
            "No administrator account found. Initial administrator created. Username: {UserName}; Password: {Password}. " +
            "The password must be changed at the first login.",
            UserName,
            DefaultPassword);
    }

    public static async Task<string> ResetPasswordAsync(IServiceProvider services, ILogger logger, CancellationToken ct = default)
    {
        var factory = services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>();
        await using var db = await factory.CreateDbContextAsync(ct);

        var normalized = UserName.ToUpperInvariant();
        var user = await db.UserAccounts.SingleOrDefaultAsync(x => x.NormalizedUserName == normalized, ct)
            ?? throw new InvalidOperationException($"Administrator account '{UserName}' was not found.");

        var temporaryPassword = $"Frpm!{Convert.ToHexString(RandomNumberGenerator.GetBytes(8))}a";
        user.PasswordHash = PasswordHashUtility.HashPassword(temporaryPassword);
        user.MustChangePassword = true;
        user.SessionVersion++;
        user.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);

        logger.LogWarning("The administrator password was reset. Existing sessions were invalidated and a password change is required at next login.");
        return temporaryPassword;
    }
}
