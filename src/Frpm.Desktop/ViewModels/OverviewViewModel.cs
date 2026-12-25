using System.Collections.ObjectModel;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Frpm.Abstractions.Models;
using Frpm.Abstractions.Services;
using Frpm.Desktop.Helpers;
using Frpm.Domain.Enums;

namespace Frpm.Desktop.ViewModels;

public sealed class OverviewTunnelRow(TunnelModel model)
{
    public TunnelModel Model { get; } = model;
    public Guid Id => model.Id;
    public string Name => model.Name;
    public string TypeBadge => model.Type.ToUpperInvariant();
    public string ProviderText => FormatHelpers.ProviderLabel(model.ProviderType);
    public string PublicAddress => FormatHelpers.PublicAddress(model);
    public bool HasPublicAddress => PublicAddress != "—";
    public string StatusLabel => FormatHelpers.RuntimeLabel(model.RuntimeState);
    public bool IsRunning => model.RuntimeState is TunnelRuntimeState.Running or TunnelRuntimeState.Starting;
    public bool IsFailed => model.RuntimeState == TunnelRuntimeState.Failed;
    public string ActionLabel => IsRunning ? "停止" : IsFailed ? "重试" : "启动";
    public string? ErrorMessage => IsFailed ? model.RuntimeMessage : null;
    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);
    public string TodayTrafficText
    {
        get
        {
            var total = (model.TodayTrafficInBytes ?? 0) + (model.TodayTrafficOutBytes ?? 0);
            return total > 0 ? $"今日 {FormatHelpers.FormatBytes(total)}" : "";
        }
    }
    public IBrush StatusBrush => model.RuntimeState switch
    {
        TunnelRuntimeState.Running => Brushes.ForestGreen,
        TunnelRuntimeState.Starting or TunnelRuntimeState.Stopping => Brushes.DarkOrange,
        TunnelRuntimeState.Failed => Brushes.Crimson,
        _ => Brushes.Gray
    };
}

public sealed class OverviewAccountRow(ProviderAccountModel model)
{
    public ProviderAccountModel Model { get; } = model;
    public Guid Id => model.Id;
    public string DisplayName => model.DisplayName;
    public string ProviderText => FormatHelpers.ProviderLabel(model.ProviderType);
    public string Subtitle => $"{ProviderText} · {model.TunnelCount} 条隧道 · {FormatHelpers.FormatRelativeTime(model.LastSyncAt)}";
    public string? RoleBadge => model.UserRole;
    public bool HasRole => !string.IsNullOrWhiteSpace(model.UserRole);
    public bool HasQuota => model.TrafficLimitBytes is > 0;
    public double QuotaPercent => HasQuota
        ? Math.Min(100, Math.Round((model.TrafficUsedBytes ?? 0) * 100.0 / model.TrafficLimitBytes!.Value))
        : 0;
    public string QuotaText => HasQuota
        ? $"{FormatHelpers.FormatBytes(model.TrafficUsedBytes ?? 0)} / {FormatHelpers.FormatBytes(model.TrafficLimitBytes)}"
        : "";
    public string BandwidthText => model.BandwidthLimitBytes is > 0
        ? $"带宽上限 {FormatHelpers.FormatBandwidth(model.BandwidthLimitBytes)}"
        : "";
    public bool HasBandwidth => !string.IsNullOrWhiteSpace(BandwidthText);
    public string? SyncError => model.LastSyncSucceeded == false ? model.LastSyncMessage : null;
    public bool HasSyncError => !string.IsNullOrWhiteSpace(SyncError);
    public IBrush StatusBrush => model.LastSyncSucceeded == false
        ? Brushes.Crimson
        : model.Enabled ? Brushes.ForestGreen : Brushes.Gray;
}

public sealed class OverviewRunRow(TunnelRunModel model)
{
    public TunnelRunModel Model { get; } = model;
    public Guid Id => model.Id;
    public string Title => $"{model.TunnelName}  v{model.CliVersion}";
    public string Summary => model.Summary ?? "";
    public bool HasSummary => !string.IsNullOrWhiteSpace(model.Summary);
    public string TimeText => FormatHelpers.FormatRelativeTime(model.StartedAt);
    public bool IsLive => model.EndedAt is null;
    public bool IsError => model.ExitCode is not null and not 0;
    public string StatusText => IsLive ? "运行中" : IsError ? $"退出 {model.ExitCode}" : "已结束";
    public IBrush StatusBrush => IsLive ? Brushes.ForestGreen : IsError ? Brushes.Crimson : Brushes.Gray;
}

public sealed class CliReadinessBadge(CliReadinessModel model)
{
    public string Label => $"{model.ProviderLabel}: {(model.HasActiveCli ? model.ActiveVersion : "未安装")}";
    public IBrush DotBrush => model.HasActiveCli ? Brushes.ForestGreen : Brushes.DarkOrange;
}

public sealed partial class OverviewViewModel : ViewModelBase
{
    private readonly IFrpmWorkspace _workspace;
    private readonly Action<string, object?> _navigate;
    private readonly Func<Func<Task>, string?, Task> _runAction;
    private readonly Func<string, Task> _copyText;

    [ObservableProperty] private int _runningCount;
    [ObservableProperty] private int _tunnelCount;
    [ObservableProperty] private double _runningPercent;
    [ObservableProperty] private string _todayTrafficTotal = "0 B";
    [ObservableProperty] private string _todayTrafficBreakdown = "出 0 B · 入 0 B";
    [ObservableProperty] private int _issueCount;
    [ObservableProperty] private string _issueSummary = "所有隧道状态正常";
    [ObservableProperty] private string _cliReadinessSummary = "0 / 0 已就绪";
    [ObservableProperty] private string _platformSummary = "—";
    [ObservableProperty] private string _uptimeText = "0 分钟";
    [ObservableProperty] private string _appVersionText = "";
    [ObservableProperty] private bool _needsOnboarding;
    [ObservableProperty] private bool _stepAccountsDone;
    [ObservableProperty] private bool _stepCliDone;
    [ObservableProperty] private bool _stepTunnelsDone;

    public ObservableCollection<OverviewTunnelRow> FeaturedTunnels { get; } = [];
    public ObservableCollection<OverviewAccountRow> Accounts { get; } = [];
    public ObservableCollection<OverviewRunRow> RecentRuns { get; } = [];
    public ObservableCollection<CliReadinessBadge> CliReadiness { get; } = [];

    public OverviewViewModel(
        IFrpmWorkspace workspace,
        Action<string, object?> navigate,
        Func<Func<Task>, string?, Task> runAction,
        Func<string, Task> copyText)
    {
        _workspace = workspace;
        _navigate = navigate;
        _runAction = runAction;
        _copyText = copyText;
    }

    public override async Task RefreshAsync(CancellationToken ct = default)
    {
        var overview = await _workspace.GetDashboardOverviewAsync(ct);
        var s = overview.Summary;
        RunningCount = s.RunningCount;
        TunnelCount = s.TunnelCount;
        RunningPercent = s.TunnelCount > 0 ? Math.Round(s.RunningCount * 100.0 / s.TunnelCount) : 0;

        var totalToday = overview.TodayTrafficInBytes + overview.TodayTrafficOutBytes;
        TodayTrafficTotal = FormatHelpers.FormatBytes(totalToday);
        TodayTrafficBreakdown = $"出 {FormatHelpers.FormatBytes(overview.TodayTrafficOutBytes)} · 入 {FormatHelpers.FormatBytes(overview.TodayTrafficInBytes)}";

        IssueCount = s.FailedCount + s.RemoteMissingCount;
        IssueSummary = IssueCount > 0
            ? $"启动失败 {s.FailedCount} · 远端缺失 {s.RemoteMissingCount}"
            : "所有隧道状态正常";

        var readyCli = overview.CliReadiness.Count(x => x.HasActiveCli);
        var totalCli = Math.Max(overview.CliReadiness.Count, s.AccountCount);
        CliReadinessSummary = $"{readyCli} / {totalCli} 已就绪";
        PlatformSummary = $"{overview.SystemSettings.OperatingSystem} / {overview.SystemSettings.Architecture}";
        UptimeText = FormatHelpers.FormatUptime(overview.SystemSettings.UptimeSeconds);
        AppVersionText = string.IsNullOrWhiteSpace(overview.SystemSettings.ApplicationVersion)
            ? "" : $"v{overview.SystemSettings.ApplicationVersion}";

        StepAccountsDone = s.AccountCount > 0;
        StepCliDone = readyCli > 0;
        StepTunnelsDone = s.TunnelCount > 0;
        NeedsOnboarding = !StepAccountsDone || !StepCliDone || !StepTunnelsDone;

        FeaturedTunnels.Clear();
        var seen = new HashSet<Guid>();
        foreach (var t in overview.AttentionTunnels.Concat(overview.ActiveTunnels))
        {
            if (seen.Add(t.Id) && FeaturedTunnels.Count < 8)
                FeaturedTunnels.Add(new OverviewTunnelRow(t));
        }

        Accounts.Clear();
        foreach (var acc in overview.Accounts) Accounts.Add(new OverviewAccountRow(acc));

        RecentRuns.Clear();
        foreach (var run in overview.RecentRuns.Take(6)) RecentRuns.Add(new OverviewRunRow(run));

        CliReadiness.Clear();
        foreach (var item in overview.CliReadiness) CliReadiness.Add(new CliReadinessBadge(item));
    }

    [RelayCommand] private void NavigateTo(string page) => _navigate(page, null);
    [RelayCommand] private void OpenTunnelLogs(Guid tunnelId) => _navigate("runs", tunnelId);
    [RelayCommand] private void OpenRun(Guid runId) => _navigate("runs", $"run:{runId}");
    [RelayCommand] private Task SyncAllAsync() => _runAction(() => _workspace.SyncAllAsync(), "已触发全量供应商同步");
    [RelayCommand] private Task StartAllAsync() => _runAction(() => _workspace.SetAllTunnelsRunningAsync(true), "已启动全部隧道");
    [RelayCommand] private Task StopAllAsync() => _runAction(() => _workspace.SetAllTunnelsRunningAsync(false), "已停止全部隧道");
    [RelayCommand] private Task SyncAccountAsync(Guid accountId) => _runAction(() => _workspace.SyncAccountAsync(accountId), "账号同步完成");
    [RelayCommand] private Task CopyAddressAsync(string address) => _copyText(address);

    [RelayCommand]
    private Task ToggleTunnelAsync(OverviewTunnelRow row) =>
        _runAction(
            () => row.IsRunning ? _workspace.StopTunnelAsync(row.Id) : _workspace.StartTunnelAsync(row.Id),
            row.IsRunning ? $"已停止 {row.Name}" : $"已启动 {row.Name}");
}
