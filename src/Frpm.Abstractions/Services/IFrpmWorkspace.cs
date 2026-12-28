using Frpm.Abstractions.Models;
using Frpm.Domain.Enums;

namespace Frpm.Abstractions.Services;

/// <summary>
/// 统一工作区抽象：桌面端默认进程内直连本地核心，未来可扩展远程 HTTP 实现管理远端 Docker 实例。
/// </summary>
public interface IFrpmWorkspace
{
    Task<DashboardModel> GetDashboardAsync(CancellationToken ct = default);
    Task<DashboardOverviewModel> GetDashboardOverviewAsync(CancellationToken ct = default);
    Task<IReadOnlyList<ProviderAccountModel>> GetAccountsAsync(CancellationToken ct = default);
    Task<ProviderAccountModel> SaveAccountAsync(SaveProviderAccountRequest request, CancellationToken ct = default);
    Task DeleteAccountAsync(Guid id, CancellationToken ct = default);
    Task SyncAccountAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<ProviderNodeModel>> GetNodesAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<TunnelModel>> GetTunnelsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<string>> GetLocalAddressesAsync(CancellationToken ct = default);
    Task<TunnelModel> SaveTunnelAsync(SaveTunnelRequest request, CancellationToken ct = default);
    Task DeleteTunnelAsync(Guid id, CancellationToken ct = default);
    Task StartTunnelAsync(Guid id, CancellationToken ct = default);
    Task StopTunnelAsync(Guid id, CancellationToken ct = default);
    Task KickTunnelAsync(Guid id, CancellationToken ct = default);
    Task SetTunnelHiddenAsync(Guid id, bool isHidden, CancellationToken ct = default);
    Task SetTunnelPinnedAsync(Guid id, bool isPinned, CancellationToken ct = default);
    Task<BatchOperationResult> SetTunnelsHiddenAsync(IReadOnlyCollection<Guid> tunnelIds, bool isHidden, CancellationToken ct = default);
    Task<LocalEndpointTestResult> TestEndpointAsync(LocalEndpointTestRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<TunnelRunModel>> GetRunsAsync(Guid? tunnelId = null, CancellationToken ct = default);
    Task<LogTailModel> TailLogAsync(Guid id, long cursor = 0, CancellationToken ct = default);
    Task ExportLogAsync(Guid id, Stream destination, CancellationToken ct = default);
    Task ValidateLogExportDestinationAsync(string? path);
    Task<(int Deleted, int Skipped)> CleanupLogsAsync(IReadOnlyCollection<Guid> excluded, Guid? tunnelId = null, CancellationToken ct = default);
    Task<IReadOnlyList<CliPackageModel>> GetPackagesAsync(CancellationToken ct = default);
    Task<CliPackageModel> InstallCliAsync(InstallCliFromUrlRequest request, CancellationToken ct = default);
    Task<CliPackageModel> InstallCliFileAsync(ProviderType provider, string version, string fileName, Stream content, long length,
        string? sha256, bool replace, bool activate, CancellationToken ct = default);
    Task ActivateCliAsync(Guid id, CancellationToken ct = default);
    Task DeleteCliAsync(Guid id, CancellationToken ct = default);
    Task<SystemSettingsModel> GetSettingsAsync(CancellationToken ct = default);
    Task<SystemSettingsModel> SaveSettingsAsync(int interval, CancellationToken ct = default);
    Task SyncAllAsync(CancellationToken ct = default);
    Task<UserPreferencesModel> GetPreferencesAsync(CancellationToken ct = default);
    Task<UserPreferencesModel> SavePreferencesAsync(SaveUserPreferencesRequest request, CancellationToken ct = default);
    Task SetAllTunnelsRunningAsync(bool running, CancellationToken ct = default);
    Task<BatchOperationResult> StartTunnelsAsync(IReadOnlyCollection<Guid> tunnelIds, CancellationToken ct = default);
    Task<BatchOperationResult> StopTunnelsAsync(IReadOnlyCollection<Guid> tunnelIds, CancellationToken ct = default);
    Task<BatchOperationResult> KickTunnelsAsync(IReadOnlyCollection<Guid> tunnelIds, CancellationToken ct = default);
    Task<BatchOperationResult> DeleteTunnelsAsync(IReadOnlyCollection<Guid> tunnelIds, CancellationToken ct = default);
}
