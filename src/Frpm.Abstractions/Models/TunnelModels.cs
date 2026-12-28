using Frpm.Domain.Enums;

namespace Frpm.Abstractions.Models;

/// <summary>
/// 管理界面使用的隧道状态快照。
/// </summary>
public sealed record TunnelModel(
    Guid Id, Guid ProviderAccountId, string ProviderAccountName, ProviderType ProviderType,
    string RemoteId, string Name, string? Remark, string Type, string? NodeId, string? NodeName,
    string? LocalAddress, int? LocalPort, string? RemoteAddress, string? ProviderStatus,
    TunnelRemoteState RemoteState, TunnelDesiredState DesiredState, TunnelRuntimeState RuntimeState,
    string? RuntimeMessage, DateTimeOffset UpdatedAt, string? ProviderDomain, string? NodeAddress,
    long? TodayTrafficInBytes = null,
    long? TodayTrafficOutBytes = null,
    long? TotalTrafficBytes = null,
    bool IsHidden = false,
    bool IsPinned = false);

/// <summary>
/// 设置本机隐藏隧道状态。
/// </summary>
public sealed record SetTunnelHiddenRequest(bool IsHidden);

/// <summary>
/// 设置本机置顶隧道状态。
/// </summary>
public sealed record SetTunnelPinnedRequest(bool IsPinned);

/// <summary>
/// 创建或更新供应商隧道所需的参数。
/// </summary>
public sealed class SaveTunnelRequest
{
    public Guid ProviderAccountId { get; set; }
    public Guid? TunnelId { get; set; }
    public string? RemoteId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Remark { get; set; }
    public string Type { get; set; } = "tcp";
    public string? NodeId { get; set; }
    public string LocalAddress { get; set; } = "127.0.0.1";
    public int? LocalPort { get; set; }
    public int? RemotePort { get; set; }
    public string? CustomDomain { get; set; }
    public Dictionary<string, string?> AdvancedOptions { get; set; } = [];
}

/// <summary>
/// 仪表盘显示的隧道汇总数据。
/// </summary>
public sealed record DashboardModel(int AccountCount, int TunnelCount, int RunningCount, int FailedCount, int RemoteMissingCount);

/// <summary>
/// 单个供应商的 CLI 就绪状态。
/// </summary>
public sealed record CliReadinessModel(
    ProviderType ProviderType,
    string ProviderLabel,
    bool HasActiveCli,
    string? ActiveVersion,
    int InstalledCount,
    int TunnelCount);

/// <summary>
/// 新版多模块首页总览数据。
/// </summary>
public sealed record DashboardOverviewModel(
    DashboardModel Summary,
    long TodayTrafficInBytes,
    long TodayTrafficOutBytes,
    long TotalTrafficBytes,
    IReadOnlyList<TunnelModel> AttentionTunnels,
    IReadOnlyList<TunnelModel> ActiveTunnels,
    IReadOnlyList<ProviderAccountModel> Accounts,
    IReadOnlyList<TunnelRunModel> RecentRuns,
    IReadOnlyList<CliReadinessModel> CliReadiness,
    SystemSettingsModel SystemSettings);

/// <summary>
/// 批量日志清理结果。
/// </summary>
public sealed record LogCleanupResult(int DeletedCount, int SkippedCount);

/// <summary>
/// 一次本地 CLI 运行的历史摘要。
/// </summary>
public sealed record TunnelRunModel(
    Guid Id, Guid TunnelId, string TunnelName, int? ProcessId, string CliVersion,
    DateTimeOffset StartedAt, DateTimeOffset? EndedAt, int? ExitCode, string? Summary);

/// <summary>
/// 从指定游标读取的增量日志片段。
/// </summary>
public sealed record LogTailModel(Guid RunId, long NextCursor, IReadOnlyList<string> Lines, bool EndOfFile);

/// <summary>
/// 待测试的本地服务端点。
/// </summary>
public sealed record LocalEndpointTestRequest(string Address, int? Port, string TunnelType);

/// <summary>
/// 本地服务端点可访问性测试结果。
/// </summary>
public sealed record LocalEndpointTestResult(
    bool Reachable,
    bool Conclusive,
    string TestedAddress,
    int? Port,
    long? ElapsedMilliseconds,
    string Message);

/// <summary>
/// 批量操作的结果汇总。
/// </summary>
public sealed record BatchOperationResult(int SuccessCount, IReadOnlyList<string> Errors)
{
    public bool HasErrors => Errors.Count > 0;
}
