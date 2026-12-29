using Frpm.Data;
using Frpm.Domain.Entities;
using Frpm.Domain.Enums;
using Frpm.Infrastructure.Providers;
using Frpm.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Frpm.Infrastructure.Sync;

[ScopedService]
public sealed class TunnelSyncService(
    IDbContextFactory<ApplicationDbContext> dbContextFactory,
    IFrpProviderFactory providerFactory,
    CredentialProtector credentialProtector,
    ILogger<TunnelSyncService> logger)
{
    public async Task SyncAsync(Guid accountId, CancellationToken cancellationToken)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var account = await db.ProviderAccounts.SingleOrDefaultAsync(x => x.Id == accountId, cancellationToken)
            ?? throw new KeyNotFoundException("供应商账号不存在。");
        if (!account.Enabled) return;

        var provider = providerFactory.Get(account.ProviderType);
        var credentials = credentialProtector.Unprotect(account.ProtectedCredentials) with { AccountId = account.Id };
        var remoteTunnels = new List<ProviderTunnel>();

        try
        {
            var page = 1;
            while (true)
            {
                var result = await provider.GetTunnelsAsync(account.ApiBaseUrl, credentials, page, cancellationToken);
                remoteTunnels.AddRange(result.Items);
                if (result.Page >= result.TotalPages) break;
                page++;
            }

            if (remoteTunnels.Any(tunnel =>
                !string.IsNullOrWhiteSpace(tunnel.NodeId) &&
                (string.IsNullOrWhiteSpace(tunnel.NodeName) || !ProviderPayloadHelper.HasNodeAddress(tunnel.PayloadJson))))
            {
                try
                {
                    var nodeLookup = (await provider.GetNodesAsync(account.ApiBaseUrl, credentials, cancellationToken))
                        .ToDictionary(node => node.Id, StringComparer.Ordinal);
                    for (var index = 0; index < remoteTunnels.Count; index++)
                    {
                        var tunnel = remoteTunnels[index];
                        if (tunnel.NodeId is { } nodeId && nodeLookup.TryGetValue(nodeId, out var node))
                        {
                            var nodeName = string.IsNullOrWhiteSpace(tunnel.NodeName) ? node.Name : tunnel.NodeName;
                            var payload = ProviderPayloadHelper.WithNodeAddress(tunnel.PayloadJson, node.Address);
                            if (nodeName != tunnel.NodeName || payload != tunnel.PayloadJson)
                            {
                                remoteTunnels[index] = tunnel with { NodeName = nodeName, PayloadJson = payload };
                            }
                        }
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogWarning(ex, "无法为供应商账号 {AccountId} 补充节点信息，隧道同步将继续。", accountId);
                }
            }

            var now = DateTimeOffset.UtcNow;
            var existing = await db.Tunnels.Where(x => x.ProviderAccountId == accountId).ToDictionaryAsync(x => x.RemoteId, cancellationToken);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var remote in remoteTunnels)
            {
                seen.Add(remote.RemoteId);
                if (!existing.TryGetValue(remote.RemoteId, out var tunnel))
                {
                    tunnel = new Tunnel { ProviderAccountId = accountId, RemoteId = remote.RemoteId, Name = remote.Name, Type = remote.Type };
                    db.Tunnels.Add(tunnel);
                    Apply(tunnel, remote, now);
                }
                else
                {
                    if (tunnel.DeletedAt is not null && tunnel.DeletedAt > now.AddDays(-7))
                    {
                        continue;
                    }
                    Apply(tunnel, remote, now);
                }
            }

            foreach (var missing in existing.Values.Where(x => x.DeletedAt is null && !seen.Contains(x.RemoteId)))
            {
                missing.RemoteState = TunnelRemoteState.RemoteMissing;
                missing.RuntimeMessage = missing.RuntimeState == TunnelRuntimeState.Running ? "远端隧道已不存在，请停止本地进程。" : missing.RuntimeMessage;
                missing.UpdatedAt = now;
            }

            try
            {
                var metrics = await provider.GetAccountMetricsAsync(account.ApiBaseUrl, credentials, cancellationToken);
                if (metrics is not null)
                {
                    account.TrafficLimitBytes = metrics.TrafficLimitBytes;
                    account.TrafficUsedBytes = metrics.TrafficUsedBytes;
                    account.BandwidthLimitBytes = metrics.BandwidthLimitBytes;
                    account.UserRole = metrics.UserRole;
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "无法为供应商账号 {AccountId} 获取用量配额，隧道同步将继续。", accountId);
            }

            account.LastSyncAt = now;
            account.LastSyncSucceeded = true;
            account.LastSyncMessage = $"同步完成，共 {remoteTunnels.Count} 条隧道。";
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "同步供应商账号 {AccountId} 失败", accountId);
            db.ChangeTracker.Clear();
            var failedAccount = await db.ProviderAccounts.SingleAsync(x => x.Id == accountId, cancellationToken);
            failedAccount.LastSyncAt = DateTimeOffset.UtcNow;
            failedAccount.LastSyncSucceeded = false;
            failedAccount.LastSyncMessage = ex.Message;
            await db.SaveChangesAsync(cancellationToken);
            throw;
        }
    }

    private static void Apply(Tunnel tunnel, ProviderTunnel remote, DateTimeOffset now)
    {
        tunnel.Name = remote.Name;
        tunnel.Remark = remote.Remark;
        tunnel.Type = remote.Type;
        tunnel.NodeId = remote.NodeId;
        tunnel.NodeName = remote.NodeName;
        tunnel.LocalAddress = remote.LocalAddress;
        tunnel.LocalPort = remote.LocalPort;
        tunnel.RemoteAddress = remote.RemoteAddress;
        tunnel.ProviderStatus = remote.ProviderStatus;
        tunnel.ProviderPayloadJson = remote.PayloadJson;
        tunnel.TodayTrafficInBytes = remote.TodayTrafficInBytes;
        tunnel.TodayTrafficOutBytes = remote.TodayTrafficOutBytes;
        tunnel.TotalTrafficBytes = remote.TotalTrafficBytes;
        tunnel.RemoteState = Normalize(remote.ProviderStatus);
        tunnel.LastSeenRemoteAt = now;
        tunnel.UpdatedAt = now;
        tunnel.DeletedAt = null;
    }

    private static TunnelRemoteState Normalize(string? status) => status?.ToLowerInvariant() switch
    {
        "active" or "online" or "running" => TunnelRemoteState.Active,
        "inactive" or "offline" or "stopped" => TunnelRemoteState.Inactive,
        _ => TunnelRemoteState.Unknown
    };
}
