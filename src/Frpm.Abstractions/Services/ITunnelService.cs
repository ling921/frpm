namespace Frpm.Abstractions.Services;

/// <summary>
/// 管理远端隧道配置、本地进程和运行历史。
/// </summary>
[RemoteService("/api/tunnels")]
[RemoteAuthorize]
public interface ITunnelService
{
    /// <summary>
    /// 获取仪表盘使用的隧道统计。
    /// </summary>
    [Get("dashboard")]
    Task<DashboardModel> GetDashboardAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 获取首页多模块总览聚合数据。
    /// </summary>
    [Get("overview")]
    Task<DashboardOverviewModel> GetOverviewAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 获取本地已知的隧道列表。
    /// </summary>
    [Get]
    Task<IReadOnlyList<TunnelModel>> GetListAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 获取 FRPM 所在机器可用于绑定的本地地址建议。
    /// </summary>
    [Get("local-addresses")]
    Task<IReadOnlyList<string>> GetLocalAddressSuggestionsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 创建或更新远端隧道并保存其本地映射。
    /// </summary>
    [Post]
    Task<TunnelModel> SaveAsync(SaveTunnelRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// 停止并删除指定远端隧道。
    /// </summary>
    [Delete("{id}")]
    Task DeleteAsync([Path] Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// 启动指定隧道的本地 CLI 进程。
    /// </summary>
    [Post("{id}/start")]
    Task StartAsync([Path] Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// 停止指定隧道的本地 CLI 进程。
    /// </summary>
    [Post("{id}/stop")]
    Task StopAsync([Path] Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// 强制下线并重置指定隧道（针对支持的供应商）。
    /// </summary>
    [Post("{id}/kick")]
    Task KickAsync([Path] Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// 设置指定隧道在本机的隐藏状态（仅影响本机视图与自启，不影响远端）。
    /// </summary>
    [Post("{id}/hidden")]
    Task SetHiddenAsync([Path] Guid id, [Body] SetTunnelHiddenRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// 设置指定隧道在本机的置顶状态（仅影响本机排序）。
    /// </summary>
    [Post("{id}/pinned")]
    Task SetPinnedAsync([Path] Guid id, [Body] SetTunnelPinnedRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// 从 FRPM 所在机器测试隧道的本地服务端点。
    /// </summary>
    [Post("test-local-endpoint")]
    Task<LocalEndpointTestResult> TestLocalEndpointAsync(LocalEndpointTestRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// 获取隧道运行历史，可按隧道筛选。
    /// </summary>
    [Get("runs")]
    Task<IReadOnlyList<TunnelRunModel>> GetRunsAsync([Query] Guid? tunnelId = null, CancellationToken cancellationToken = default);
}
