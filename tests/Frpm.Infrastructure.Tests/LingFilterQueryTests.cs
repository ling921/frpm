using Frpm.Data;
using Frpm.Domain.Entities;
using Frpm.Domain.Enums;
using Frpm.Infrastructure.Filters;
using Ling.Filter;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Frpm.Infrastructure.Tests;

public sealed class LingFilterQueryTests
{
    [Fact]
    public async Task TunnelQueryFilter_translates_null_check_keyword_and_default_navigation_sort_on_sqlite()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options;
        await using var db = new ApplicationDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var accB = new ProviderAccount { DisplayName = "Beta", ProviderType = ProviderType.MeFrp, ApiBaseUrl = "https://b.test", ProtectedCredentials = "x" };
        var accA = new ProviderAccount { DisplayName = "Alpha", ProviderType = ProviderType.SakuraFrp, ApiBaseUrl = "https://a.test", ProtectedCredentials = "x" };
        db.ProviderAccounts.AddRange(accB, accA);

        var t1 = new Tunnel { ProviderAccount = accB, RemoteId = "1", Name = "web-pinned", Type = "http", NodeName = "HK", IsPinned = true, LocalAddress = "127.0.0.1" };
        var t2 = new Tunnel { ProviderAccount = accA, RemoteId = "2", Name = "ssh-alpha", Type = "tcp", NodeName = "JP", IsPinned = false, LocalAddress = "10.0.0.2" };
        var t3 = new Tunnel { ProviderAccount = accB, RemoteId = "3", Name = "game-beta", Type = "udp", NodeName = "CN", IsPinned = false, LocalAddress = "192.168.1.5" };
        var tDeleted = new Tunnel { ProviderAccount = accA, RemoteId = "4", Name = "deleted-tunnel", Type = "tcp", DeletedAt = DateTimeOffset.UtcNow };
        db.Tunnels.AddRange(t1, t2, t3, tDeleted);
        await db.SaveChangesAsync();

        var allActive = await db.Tunnels
            .AsNoTracking()
            .Include(x => x.ProviderAccount)
            .ApplyQuery(new TunnelQueryFilter { IsDeleted = false })
            .ToListAsync();

        Assert.Equal(["web-pinned", "ssh-alpha", "game-beta"], allActive.Select(x => x.Name));

        var keywordMatches = await db.Tunnels
            .AsNoTracking()
            .Include(x => x.ProviderAccount)
            .ApplyQuery(new TunnelQueryFilter { IsDeleted = false, Keyword = "10.0.0" })
            .ToListAsync();

        Assert.Single(keywordMatches);
        Assert.Equal("ssh-alpha", keywordMatches[0].Name);
    }

    [Fact]
    public async Task TunnelRunQueryFilter_filters_by_tunnel_sorts_descending_and_pages_on_sqlite()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options;
        await using var db = new ApplicationDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var account = new ProviderAccount { DisplayName = "ME", ProviderType = ProviderType.MeFrp, ApiBaseUrl = "https://me.test", ProtectedCredentials = "x" };
        var tunnelA = new Tunnel { ProviderAccount = account, RemoteId = "1", Name = "A", Type = "tcp" };
        var tunnelB = new Tunnel { ProviderAccount = account, RemoteId = "2", Name = "B", Type = "tcp" };
        var cli = new CliPackage { ProviderType = ProviderType.MeFrp, Version = "0.72.0", OperatingSystem = "linux", Architecture = "x64", InstallDirectory = "/bin", ExecutablePath = "/bin/mefrpc", Sha256 = "abc" };
        db.AddRange(account, tunnelA, tunnelB, cli);

        var baseTime = new DateTimeOffset(2026, 12, 28, 0, 0, 0, TimeSpan.Zero);
        db.TunnelRuns.AddRange(
            new TunnelRun { Tunnel = tunnelA, CliPackage = cli, ExecutablePath = "/bin/mefrpc", LogPath = "/1.log", StartedAt = baseTime.AddMinutes(1), Summary = "run-1" },
            new TunnelRun { Tunnel = tunnelA, CliPackage = cli, ExecutablePath = "/bin/mefrpc", LogPath = "/2.log", StartedAt = baseTime.AddMinutes(3), Summary = "run-3" },
            new TunnelRun { Tunnel = tunnelA, CliPackage = cli, ExecutablePath = "/bin/mefrpc", LogPath = "/3.log", StartedAt = baseTime.AddMinutes(2), Summary = "run-2" },
            new TunnelRun { Tunnel = tunnelB, CliPackage = cli, ExecutablePath = "/bin/mefrpc", LogPath = "/4.log", StartedAt = baseTime.AddMinutes(4), Summary = "other" });
        await db.SaveChangesAsync();

        var filter = new TunnelRunQueryFilter { TunnelId = tunnelA.Id, Page = 1, PageSize = 2 };
        var page1 = await db.TunnelRuns.AsNoTracking().ApplyQuery(filter).ToListAsync();

        Assert.Equal(["run-3", "run-2"], page1.Select(x => x.Summary));
    }
}
