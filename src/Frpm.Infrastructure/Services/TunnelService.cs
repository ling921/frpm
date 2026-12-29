using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.Json;
using Frpm.Abstractions.Models;
using Frpm.Abstractions.Services;
using Frpm.Data;
using Frpm.Domain.Entities;
using Frpm.Domain.Enums;
using Frpm.Infrastructure.Concurrency;
using Frpm.Infrastructure.Filters;
using Frpm.Infrastructure.Providers;
using Frpm.Infrastructure.Runtime;
using Frpm.Infrastructure.Security;
using Ling.Filter;
using Mapster;
using MapsterMapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Frpm.Infrastructure.Services;

[ScopedService(typeof(ITunnelService))]
public sealed class TunnelService(
    IDbContextFactory<ApplicationDbContext> dbContextFactory,
    IFrpProviderFactory providerFactory,
    CredentialProtector credentialProtector,
    ITunnelProcessSupervisor supervisor,
    OperationLock operationLock,
    IMapper mapper,
    ILogger<TunnelService> logger) : ITunnelService
{
    public async Task<DashboardModel> GetDashboardAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        return new(
            await db.ProviderAccounts.CountAsync(cancellationToken),
            await db.Tunnels.CountAsync(x => x.DeletedAt == null && !x.IsHidden, cancellationToken),
            await db.Tunnels.CountAsync(x => x.DeletedAt == null && !x.IsHidden && x.RuntimeState == TunnelRuntimeState.Running, cancellationToken),
            await db.Tunnels.CountAsync(x => x.DeletedAt == null && !x.IsHidden && x.RuntimeState == TunnelRuntimeState.Failed, cancellationToken),
            await db.Tunnels.CountAsync(x => x.DeletedAt == null && !x.IsHidden && x.RemoteState == TunnelRemoteState.RemoteMissing, cancellationToken));
    }

    public async Task<DashboardOverviewModel> GetOverviewAsync(CancellationToken cancellationToken = default)
    {
        var allTunnels = await GetListAsync(cancellationToken);
        var tunnels = allTunnels.Where(x => !x.IsHidden).ToList();
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        var accounts = await db.ProviderAccounts.AsNoTracking()
            .OrderBy(x => x.DisplayName)
            .ToListAsync(cancellationToken);
        var tunnelCountsByAccount = tunnels.GroupBy(x => x.ProviderAccountId)
            .ToDictionary(g => g.Key, g => g.Count());
        var accountModels = accounts.Select(account => new ProviderAccountModel(
            account.Id,
            account.ProviderType,
            account.DisplayName,
            account.ApiBaseUrl,
            account.Enabled,
            account.LastSyncAt,
            account.LastSyncSucceeded,
            account.LastSyncMessage,
            tunnelCountsByAccount.GetValueOrDefault(account.Id),
            providerFactory.Get(account.ProviderType).Capabilities,
            TrafficLimitBytes: account.TrafficLimitBytes,
            TrafficUsedBytes: account.TrafficUsedBytes,
            BandwidthLimitBytes: account.BandwidthLimitBytes,
            UserRole: account.UserRole)).ToList();

        var recentRuns = await db.TunnelRuns.AsNoTracking()
            .Include(x => x.Tunnel)
            .Include(x => x.CliPackage)
            .OrderByDescending(x => x.StartedAt)
            .Take(8)
            .ProjectToType<TunnelRunModel>()
            .ToListAsync(cancellationToken);

        var packages = await db.CliPackages.AsNoTracking()
            .Where(x => x.DeletedAt == null)
            .ToListAsync(cancellationToken);
        var configuredProviders = accountModels.Select(x => x.ProviderType)
            .Concat(packages.Select(x => x.ProviderType))
            .Distinct()
            .OrderBy(x => x)
            .ToList();
        var cliReadiness = configuredProviders.Select(providerType =>
        {
            var providerPackages = packages.Where(x => x.ProviderType == providerType).ToList();
            var active = providerPackages.FirstOrDefault(x => x.IsActive);
            var label = BuiltInProviderCatalog.All.FirstOrDefault(x => x.Type == providerType)?.DisplayName
                ?? providerType.ToString();
            return new CliReadinessModel(
                providerType,
                label,
                active is not null,
                active?.Version,
                providerPackages.Count,
                tunnels.Count(x => x.ProviderType == providerType));
        }).ToList();

        var config = await db.SystemConfigurations.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == SystemConfiguration.SingletonId, cancellationToken);
        var now = DateTimeOffset.UtcNow;
        var systemSettings = config is null
            ? new SystemSettingsModel(60, Guid.Empty, "", "", "", "", "", now, now, 0, null, null)
            : new SystemSettingsModel(
                config.ProviderSyncIntervalSeconds,
                config.InstanceId,
                config.OperatingSystem,
                config.OperatingSystemDescription,
                config.Architecture,
                config.FrameworkDescription,
                config.ApplicationVersion,
                config.FirstStartedAt,
                config.LastStartedAt,
                Math.Max(0, (long)(now - config.LastStartedAt).TotalSeconds),
                accounts.Max(x => x.LastSyncAt),
                null);

        var summary = new DashboardModel(
            accountModels.Count,
            tunnels.Count,
            tunnels.Count(x => x.RuntimeState == TunnelRuntimeState.Running),
            tunnels.Count(x => x.RuntimeState == TunnelRuntimeState.Failed),
            tunnels.Count(x => x.RemoteState == TunnelRemoteState.RemoteMissing));

        var attentionTunnels = tunnels
            .Where(x => x.RuntimeState == TunnelRuntimeState.Failed || x.RemoteState == TunnelRemoteState.RemoteMissing)
            .OrderByDescending(x => x.UpdatedAt)
            .Take(6)
            .ToList();
        var activeTunnels = tunnels
            .Where(x => x.RuntimeState is TunnelRuntimeState.Running or TunnelRuntimeState.Starting)
            .OrderByDescending(x => (x.TodayTrafficInBytes ?? 0) + (x.TodayTrafficOutBytes ?? 0))
            .ThenBy(x => x.Name)
            .Take(8)
            .ToList();

        return new DashboardOverviewModel(
            summary,
            tunnels.Sum(x => x.TodayTrafficInBytes ?? 0),
            tunnels.Sum(x => x.TodayTrafficOutBytes ?? 0),
            tunnels.Sum(x => x.TotalTrafficBytes ?? 0),
            attentionTunnels,
            activeTunnels,
            accountModels,
            recentRuns,
            cliReadiness,
            systemSettings);
    }

    public async Task<IReadOnlyList<TunnelModel>> GetListAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var filter = new TunnelQueryFilter { IsDeleted = false };
        var tunnels = await db.Tunnels
            .AsNoTracking()
            .Include(x => x.ProviderAccount)
            .ApplyQuery(filter)
            .ToListAsync(cancellationToken);
        return tunnels.Select(tunnel =>
        {
            var model = mapper.Map<TunnelModel>(tunnel);
            var displayName = tunnel.ProviderAccount?.ProviderType == ProviderType.LoliaFrp &&
                              !string.IsNullOrWhiteSpace(tunnel.Remark) &&
                              LoliaFrpProvider.IsAlphanumericIdentifier(tunnel.Name)
                ? tunnel.Remark
                : model.Name;

            return model with
            {
                Name = displayName,
                ProviderDomain = ReadPayloadValue(tunnel.ProviderPayloadJson, "domain"),
                NodeAddress = ReadPayloadValue(tunnel.ProviderPayloadJson, "node_address")
            };
        }).ToList();
    }

    public Task<IReadOnlyList<string>> GetLocalAddressSuggestionsAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var suggestions = new List<string> { "127.0.0.1", "0.0.0.0", "::1", "::" };
        try
        {
            var interfaceAddresses = NetworkInterface.GetAllNetworkInterfaces()
                .Where(network => network.OperationalStatus == OperationalStatus.Up)
                .SelectMany(network => network.GetIPProperties().UnicastAddresses)
                .Select(address => address.Address)
                .Where(address => address.AddressFamily is AddressFamily.InterNetwork or AddressFamily.InterNetworkV6)
                .Where(address => !IPAddress.IsLoopback(address) && !address.IsIPv6LinkLocal)
                .Select(address => address.ToString())
                .OrderBy(address => address.Contains(':'))
                .ThenBy(address => address, StringComparer.OrdinalIgnoreCase);
            suggestions.AddRange(interfaceAddresses);
        }
        catch (NetworkInformationException)
        {
            // Wildcard and loopback suggestions remain available when interface enumeration is unavailable.
        }

        return Task.FromResult<IReadOnlyList<string>>(suggestions.Distinct(StringComparer.OrdinalIgnoreCase).ToList());
    }

    public async Task<TunnelModel> SaveAsync(SaveTunnelRequest request, CancellationToken cancellationToken = default)
    {
        await using var gate = await operationLock.AcquireAsync($"account:{request.ProviderAccountId}:save", cancellationToken);
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var account = await db.ProviderAccounts.SingleOrDefaultAsync(x => x.Id == request.ProviderAccountId, cancellationToken)
            ?? throw new KeyNotFoundException("供应商账号不存在。");
        var provider = providerFactory.Get(account.ProviderType);
        NormalizeAndValidateRequest(request, account.ProviderType);
        var credentials = credentialProtector.Unprotect(account.ProtectedCredentials) with { AccountId = account.Id };
        if (request.TunnelId is null && provider.Capabilities.HasNodes && string.IsNullOrWhiteSpace(request.NodeId))
        {
            throw new InvalidOperationException("创建隧道时必须选择节点。");
        }

        if (request.TunnelId is { } tunnelId)
        {
            var entity = await db.Tunnels.SingleOrDefaultAsync(x => x.Id == tunnelId && x.ProviderAccountId == account.Id, cancellationToken)
                ?? throw new KeyNotFoundException("隧道不存在。");
            request.NodeId = entity.NodeId;

            var wasRunning = entity.RuntimeState == TunnelRuntimeState.Running;
            if (wasRunning)
            {
                await supervisor.StopAsync(entity.Id, "保存前暂时停止隧道。", cancellationToken);
            }
            if (provider.Capabilities.SupportsKick)
            {
                try
                {
                    await provider.KickTunnelAsync(account.ApiBaseUrl, credentials, entity.RemoteId, cancellationToken);
                    await Task.Delay(500, cancellationToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogWarning(ex, "更新前下线远端会话失败，将继续更新。");
                }
            }

            var remote = await provider.UpdateTunnelAsync(account.ApiBaseUrl, credentials, ToProvider(entity), request, cancellationToken);

            if (wasRunning)
            {
                try
                {
                    await supervisor.StartAsync(entity.Id, cancellationToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogWarning(ex, "更新后自动重启隧道失败。");
                }
            }

            remote = await EnrichNodeAsync(provider, account.ApiBaseUrl, credentials, remote, cancellationToken);
            Apply(entity, remote);
            await db.SaveChangesAsync(cancellationToken);
            entity.ProviderAccount = account;
            return mapper.Map<TunnelModel>(entity);
        }
        else
        {
            var remotes = await provider.CreateTunnelsAsync(account.ApiBaseUrl, credentials, request, cancellationToken);
            Tunnel? primaryEntity = null;
            foreach (var remoteTunnel in remotes)
            {
                var enrichedRemote = await EnrichNodeAsync(provider, account.ApiBaseUrl, credentials, remoteTunnel, cancellationToken);
                var curEntity = await db.Tunnels.SingleOrDefaultAsync(x => x.ProviderAccountId == account.Id && x.RemoteId == enrichedRemote.RemoteId, cancellationToken)
                    ?? new Tunnel { ProviderAccountId = account.Id, RemoteId = enrichedRemote.RemoteId, Name = enrichedRemote.Name, Type = enrichedRemote.Type };
                if (db.Entry(curEntity).State == EntityState.Detached) db.Tunnels.Add(curEntity);
                Apply(curEntity, enrichedRemote);
                primaryEntity ??= curEntity;
            }
            await db.SaveChangesAsync(cancellationToken);
            if (primaryEntity is not null)
            {
                primaryEntity.ProviderAccount = account;
                return mapper.Map<TunnelModel>(primaryEntity);
            }
            throw new InvalidOperationException("供应商未返回创建的隧道。");
        }
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var gate = await operationLock.AcquireAsync($"tunnel:{id}:delete", cancellationToken);
        try
        {
            await supervisor.StopAsync(id, "删除隧道。", cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "停止待删除隧道 {TunnelId} 的进程时出现异常，将继续清理记录。", id);
        }

        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var tunnel = await db.Tunnels.Include(x => x.ProviderAccount).SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (tunnel is null)
        {
            logger.LogInformation("隧道 {TunnelId} 在本地已不存在，无需重复删除。", id);
            return;
        }
        if (tunnel.DeletedAt is not null)
        {
            logger.LogInformation("隧道 {TunnelId} 在本地已标记删除，无需重复删除。", id);
            return;
        }

        if (tunnel.ProviderAccount is not null && tunnel.RemoteState != TunnelRemoteState.RemoteMissing)
        {
            try
            {
                var provider = providerFactory.Get(tunnel.ProviderAccount.ProviderType);
                var credentials = credentialProtector.Unprotect(tunnel.ProviderAccount.ProtectedCredentials) with { AccountId = tunnel.ProviderAccount.Id };
                await provider.DeleteTunnelAsync(tunnel.ProviderAccount.ApiBaseUrl, credentials, ToProvider(tunnel), cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "远端隧道 {TunnelId} ({RemoteId}) 删除失败，仍将清理本地记录。", tunnel.Id, tunnel.RemoteId);
            }
        }
        tunnel.RemoteState = TunnelRemoteState.Deleted;
        tunnel.DesiredState = TunnelDesiredState.Stopped;
        tunnel.RuntimeState = TunnelRuntimeState.Stopped;
        tunnel.DeletedAt = DateTimeOffset.UtcNow;
        tunnel.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task StartAsync(Guid id, CancellationToken cancellationToken = default) => supervisor.StartAsync(id, cancellationToken);
    public Task StopAsync(Guid id, CancellationToken cancellationToken = default) => supervisor.StopAsync(id, "管理员手动停止。", cancellationToken);

    public async Task KickAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await supervisor.StopAsync(id, "管理员强制下线。", cancellationToken);
        await using var gate = await operationLock.AcquireAsync($"tunnel:{id}", cancellationToken);
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var tunnel = await db.Tunnels.Include(x => x.ProviderAccount).SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new KeyNotFoundException("隧道不存在。");
        var provider = providerFactory.Get(tunnel.ProviderAccount.ProviderType);
        var credentials = credentialProtector.Unprotect(tunnel.ProviderAccount.ProtectedCredentials) with { AccountId = tunnel.ProviderAccount.Id };
        await provider.KickTunnelAsync(tunnel.ProviderAccount.ApiBaseUrl, credentials, tunnel.RemoteId, cancellationToken);
        await provider.SetTunnelDisabledAsync(tunnel.ProviderAccount.ApiBaseUrl, credentials, tunnel.RemoteId, false, cancellationToken);
        tunnel.RemoteState = TunnelRemoteState.Inactive;
        tunnel.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task SetHiddenAsync(Guid id, SetTunnelHiddenRequest request, CancellationToken cancellationToken = default)
    {
        bool shouldStop;
        await using (var checkDb = await dbContextFactory.CreateDbContextAsync(cancellationToken))
        {
            var existing = await checkDb.Tunnels.AsNoTracking()
                .SingleOrDefaultAsync(x => x.Id == id && x.DeletedAt == null, cancellationToken)
                ?? throw new KeyNotFoundException("隧道不存在。");
            shouldStop = request.IsHidden && (
                existing.RuntimeState is TunnelRuntimeState.Running or TunnelRuntimeState.Starting ||
                existing.DesiredState == TunnelDesiredState.Running);
        }

        if (shouldStop)
        {
            await supervisor.StopAsync(id, "隧道已在本机隐藏并停止。", cancellationToken);
        }

        await using var gate = await operationLock.AcquireAsync($"tunnel:{id}", cancellationToken);
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var tunnel = await db.Tunnels.SingleOrDefaultAsync(x => x.Id == id && x.DeletedAt == null, cancellationToken)
            ?? throw new KeyNotFoundException("隧道不存在。");
        tunnel.IsHidden = request.IsHidden;
        tunnel.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task SetPinnedAsync(Guid id, SetTunnelPinnedRequest request, CancellationToken cancellationToken = default)
    {
        await using var gate = await operationLock.AcquireAsync($"tunnel:{id}", cancellationToken);
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var tunnel = await db.Tunnels.SingleOrDefaultAsync(x => x.Id == id && x.DeletedAt == null, cancellationToken)
            ?? throw new KeyNotFoundException("隧道不存在。");
        tunnel.IsPinned = request.IsPinned;
        tunnel.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task<LocalEndpointTestResult> TestLocalEndpointAsync(LocalEndpointTestRequest request, CancellationToken cancellationToken = default) =>
        LocalEndpointProbe.TestAsync(request, cancellationToken);

    public async Task<IReadOnlyList<TunnelRunModel>> GetRunsAsync(Guid? tunnelId = null, CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var filter = new TunnelRunQueryFilter { TunnelId = tunnelId, Page = 1, PageSize = 200 };
        return await db.TunnelRuns
            .AsNoTracking()
            .Include(x => x.Tunnel)
            .Include(x => x.CliPackage)
            .ApplyQuery(filter)
            .ProjectToType<TunnelRunModel>()
            .ToListAsync(cancellationToken);
    }

    private static ProviderTunnel ToProvider(Tunnel x) => new(x.RemoteId, x.Name, x.Remark, x.Type, x.NodeId, x.NodeName,
        x.LocalAddress, x.LocalPort, x.RemoteAddress, x.ProviderStatus, x.ProviderPayloadJson);

    private static string? ReadPayloadValue(string payload, string propertyName)
    {
        try
        {
            using var document = JsonDocument.Parse(payload);
            if (!document.RootElement.TryGetProperty(propertyName, out var value)) return null;
            var result = value.ValueKind == JsonValueKind.String ? value.GetString() : value.ToString();
            return string.IsNullOrWhiteSpace(result) ? null : result.Trim();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private async Task<ProviderTunnel> EnrichNodeAsync(
        IFrpProvider provider,
        string apiBaseUrl,
        ProviderCredentials credentials,
        ProviderTunnel tunnel,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(tunnel.NodeId) ||
            (!string.IsNullOrWhiteSpace(tunnel.NodeName) && ProviderPayloadHelper.HasNodeAddress(tunnel.PayloadJson)))
        {
            return tunnel;
        }

        try
        {
            var nodes = await provider.GetNodesAsync(apiBaseUrl, credentials, cancellationToken);
            var node = nodes.FirstOrDefault(n => string.Equals(n.Id, tunnel.NodeId, StringComparison.Ordinal));
            if (node is null) return tunnel;
            var nodeName = string.IsNullOrWhiteSpace(tunnel.NodeName) ? node.Name : tunnel.NodeName;
            var payload = ProviderPayloadHelper.WithNodeAddress(tunnel.PayloadJson, node.Address);
            return tunnel with { NodeName = nodeName, PayloadJson = payload };
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "无法为隧道 {RemoteId} 补充节点信息，保存将继续。", tunnel.RemoteId);
            return tunnel;
        }
    }

    private static void Apply(Tunnel entity, ProviderTunnel remote)
    {
        entity.Name = remote.Name;
        entity.Remark = remote.Remark;
        entity.Type = remote.Type;
        entity.NodeId = remote.NodeId;
        entity.NodeName = remote.NodeName;
        entity.LocalAddress = remote.LocalAddress;
        entity.LocalPort = remote.LocalPort;
        entity.RemoteAddress = remote.RemoteAddress;
        entity.ProviderStatus = remote.ProviderStatus;
        entity.ProviderPayloadJson = remote.PayloadJson;
        entity.RemoteState = remote.ProviderStatus?.ToLowerInvariant() switch
        {
            "active" or "online" or "running" => TunnelRemoteState.Active,
            "inactive" or "offline" or "stopped" => TunnelRemoteState.Inactive,
            _ => TunnelRemoteState.Unknown
        };
        entity.LastSeenRemoteAt = entity.UpdatedAt = DateTimeOffset.UtcNow;
        entity.DeletedAt = null;
    }

    private static void NormalizeAndValidateRequest(SaveTunnelRequest request, ProviderType providerType)
    {
        request.Type = (request.Type ?? "").Trim().ToLowerInvariant();
        if (!TunnelInputRules.TypesFor(providerType, isEditing: request.TunnelId is not null).Contains(request.Type, StringComparer.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("当前供应商不支持所选隧道类型。");
        }

        if (TunnelInputRules.RequiresLocalEndpoint(providerType, request.Type))
        {
            request.LocalAddress = request.LocalAddress?.Trim() ?? "";
            if (string.IsNullOrWhiteSpace(request.LocalAddress)) throw new InvalidOperationException("本地地址不能为空。");
            if (request.LocalPort is not (> 0 and <= 65_535)) throw new InvalidOperationException("本地端口必须在 1–65535 之间。");
        }
        else
        {
            request.LocalAddress = "";
            request.LocalPort = null;
        }

        if (TunnelInputRules.IsDomainType(request.Type))
        {
            var domains = TunnelInputRules.ParseDomains(request.CustomDomain);
            if (domains.Count == 0) throw new InvalidOperationException("HTTP(S) 隧道至少需要一个绑定域名。");
            var maximum = TunnelInputRules.MaximumDomains(providerType);
            if (domains.Count > maximum)
            {
                throw new InvalidOperationException($"当前供应商最多支持 {maximum} 个绑定域名。");
            }
            foreach (var domain in domains)
            {
                if (domain.Contains("://", StringComparison.Ordinal)
                    || domain.Contains('/')
                    || domain.Contains(':')
                    || Uri.CheckHostName(domain) != UriHostNameType.Dns)
                {
                    throw new InvalidOperationException($"绑定域名“{domain}”格式无效，请勿包含协议、端口或路径。");
                }
            }
            request.CustomDomain = string.Join(", ", domains);
            request.RemotePort = null;
        }
        else
        {
            request.CustomDomain = null;
            if (TunnelInputRules.UsesRemotePort(providerType, request.Type)
                && request.RemotePort is not null and not (>= 0 and <= 65_535))
            {
                throw new InvalidOperationException("远程端口必须在 0–65535 之间。");
            }
            if (!TunnelInputRules.UsesRemotePort(providerType, request.Type)) request.RemotePort = null;
        }
    }
}
