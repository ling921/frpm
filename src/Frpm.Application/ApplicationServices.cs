using Frpm.Data;
using Frpm.Domain.Entities;
using Frpm.Abstractions.Services;
using Frpm.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Frpm.Application;

public static class ApplicationServices
{
    public static IServiceCollection AddFrpmApplication(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddFrpmInfrastructure(configuration);
        services.AddSingleton<IProviderOAuthCallback>(provider =>
            (IProviderOAuthCallback)provider.GetRequiredService<IProviderOAuthService>());
        services.AddSingleton<FrpmWorkspace>();
        services.AddSingleton<IFrpmWorkspace>(provider => provider.GetRequiredService<FrpmWorkspace>());
        services.AddSingleton<DesktopOAuthFlow>();
        return services;
    }

    public static async Task InitializeFrpmDatabaseAsync(
        this IServiceProvider services, string? localUserId = null, CancellationToken cancellationToken = default)
    {
        var factory = services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>();
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await db.Database.MigrateAsync(cancellationToken);
        if (localUserId is not null && !await db.UserAccounts.AnyAsync(x => x.Id == localUserId, cancellationToken))
        {
            // Desktop access is granted by the OS user session; there is no Web login/password.
            db.UserAccounts.Add(new UserAccount
            {
                Id = localUserId,
                UserName = "desktop",
                NormalizedUserName = "DESKTOP"
            });
            await db.SaveChangesAsync(cancellationToken);
        }
    }
}
