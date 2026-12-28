using System.Collections.ObjectModel;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Frpm.Abstractions.Models;
using Frpm.Abstractions.Services;
using Frpm.Desktop.Helpers;
using Frpm.Domain.Enums;

namespace Frpm.Desktop.ViewModels;

public sealed record ProviderFilterOption(Guid? Id, string Label)
{
    public override string ToString() => Label;
}

public sealed partial class TunnelRowViewModel(TunnelModel model, bool supportsKick) : ObservableObject
{
    [ObservableProperty] private bool _isSelected;
    public TunnelModel Model { get; } = model;
    public Guid Id => model.Id;
    public string Name => model.Name;
    public string TypeBadge => model.Type.ToUpperInvariant();
    public string MetaText => $"{model.ProviderAccountName} · {model.NodeName ?? model.NodeId ?? "未指定节点"}";
    public IReadOnlyList<string> PublicAddresses { get; } = FormatHelpers.PublicAddresses(model);
    public IReadOnlyList<string> VisibleAddresses => PublicAddresses.Count <= 2 ? PublicAddresses : PublicAddresses.Take(2).ToList();
    public bool HasExtraAddresses => PublicAddresses.Count > 2;
    public string ExtraCountLabel => $"+{PublicAddresses.Count - 2}";
    public string AllAddressesJoined => string.Join(Environment.NewLine, PublicAddresses);
    public string PublicAddress => FormatHelpers.PublicAddress(model);
    public bool HasPublicAddress => PublicAddresses.Count > 0;
    public string LocalEndpoint => FormatHelpers.LocalEndpoint(model);
    public string StatusLabel => FormatHelpers.RuntimeLabel(model.RuntimeState);
    public bool IsRunning => model.RuntimeState is TunnelRuntimeState.Running or TunnelRuntimeState.Starting;
    public bool IsFailed => model.RuntimeState == TunnelRuntimeState.Failed;
    public bool IsHidden => model.IsHidden;
    public bool IsPinned => model.IsPinned;
    public bool IsPinnedVisible => model.IsPinned && !model.IsHidden;
    public bool IsPendingAutoStart => IsFailed && model.DesiredState == TunnelDesiredState.Running;
    public string ToggleLabel => IsRunning ? "停止" : "启动";
    public string PinTooltip => model.IsPinned ? "取消置顶" : "置顶";
    public string HideTooltip => model.IsHidden ? "取消隐藏（恢复显示）" : "在本机隐藏";
    public bool SupportsKick { get; } = supportsKick;
    public string? ErrorMessage => IsFailed ? model.RuntimeMessage : null;
    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);
    public string TodayTrafficText
    {
        get
        {
            var total = (model.TodayTrafficInBytes ?? 0) + (model.TodayTrafficOutBytes ?? 0);
            return total > 0 ? FormatHelpers.FormatBytes(total) : "—";
        }
    }
    public IBrush StatusBrush => model.RuntimeState switch
    {
        TunnelRuntimeState.Running => new SolidColorBrush(Color.Parse("#16A34A")),
        TunnelRuntimeState.Starting or TunnelRuntimeState.Stopping => new SolidColorBrush(Color.Parse("#D97706")),
        TunnelRuntimeState.Failed => new SolidColorBrush(Color.Parse("#DC2626")),
        _ => new SolidColorBrush(Color.Parse("#71717A"))
    };
}

public sealed partial class TunnelsViewModel : ViewModelBase
{
    private readonly IFrpmWorkspace _workspace;
    private readonly Action<string, object?> _navigate;
    private readonly Func<Func<Task>, string?, Task> _runAction;
    private readonly Func<string, Task> _copyText;
    private readonly Func<TunnelModel?, IReadOnlyList<ProviderAccountModel>, Task> _openEditor;
    private readonly Func<string, Task<bool>> _confirm;

    private List<TunnelModel> _allTunnels = [];
    private List<ProviderAccountModel> _accounts = [];

    [ObservableProperty] private string _searchQuery = "";
    [ObservableProperty] private string _statusFilter = "all";
    [ObservableProperty] private ProviderFilterOption? _selectedProviderFilter;
    [ObservableProperty] private int _selectedCount;
    [ObservableProperty] private bool _hasSelection;
    [ObservableProperty] private bool _canCreate;
    [ObservableProperty] private string _subtitle = "共 0 条隧道";
    [ObservableProperty] private int _allCount;
    [ObservableProperty] private int _runningCount;
    [ObservableProperty] private int _stoppedCount;
    [ObservableProperty] private int _issueCount;
    [ObservableProperty] private int _hiddenCount;

    public bool IsAllFilter => StatusFilter == "all";
    public bool IsRunningFilter => StatusFilter == "running";
    public bool IsStoppedFilter => StatusFilter == "stopped";
    public bool IsIssueFilter => StatusFilter == "issue";
    public bool IsHiddenFilter => StatusFilter == "hidden";
    public bool IsNotHiddenFilter => StatusFilter != "hidden";

    public ObservableCollection<ProviderFilterOption> ProviderFilters { get; } = [];
    public ObservableCollection<TunnelRowViewModel> Tunnels { get; } = [];

    public TunnelsViewModel(
        IFrpmWorkspace workspace,
        Action<string, object?> navigate,
        Func<Func<Task>, string?, Task> runAction,
        Func<string, Task> copyText,
        Func<TunnelModel?, IReadOnlyList<ProviderAccountModel>, Task> openEditor,
        Func<string, Task<bool>> confirm)
    {
        _workspace = workspace;
        _navigate = navigate;
        _runAction = runAction;
        _copyText = copyText;
        _openEditor = openEditor;
        _confirm = confirm;
    }

    partial void OnSearchQueryChanged(string value) => ApplyFilter();
    partial void OnSelectedProviderFilterChanged(ProviderFilterOption? value) => ApplyFilter();

    partial void OnStatusFilterChanged(string value)
    {
        OnPropertyChanged(nameof(IsAllFilter));
        OnPropertyChanged(nameof(IsRunningFilter));
        OnPropertyChanged(nameof(IsStoppedFilter));
        OnPropertyChanged(nameof(IsIssueFilter));
        OnPropertyChanged(nameof(IsHiddenFilter));
        OnPropertyChanged(nameof(IsNotHiddenFilter));
        ApplyFilter();
    }

    public override async Task RefreshAsync(CancellationToken ct = default)
    {
        var prevSelected = Tunnels.Where(x => x.IsSelected).Select(x => x.Id).ToHashSet();
        var prevProviderId = SelectedProviderFilter?.Id;

        _accounts = (await _workspace.GetAccountsAsync(ct)).ToList();
        _allTunnels = (await _workspace.GetTunnelsAsync(ct)).ToList();
        CanCreate = _accounts.Count > 0;

        ProviderFilters.Clear();
        ProviderFilters.Add(new ProviderFilterOption(null, "全部供应商"));
        foreach (var acc in _accounts)
        {
            ProviderFilters.Add(new ProviderFilterOption(acc.Id, acc.DisplayName));
        }
        SelectedProviderFilter = ProviderFilters.FirstOrDefault(p => p.Id == prevProviderId) ?? ProviderFilters[0];

        var visibleTunnels = _allTunnels.Where(t => !t.IsHidden).ToList();
        AllCount = visibleTunnels.Count;
        HiddenCount = _allTunnels.Count - visibleTunnels.Count;
        RunningCount = visibleTunnels.Count(t => t.RuntimeState is TunnelRuntimeState.Running or TunnelRuntimeState.Starting);
        IssueCount = visibleTunnels.Count(t => t.RuntimeState == TunnelRuntimeState.Failed || t.RemoteState == TunnelRemoteState.RemoteMissing);
        StoppedCount = visibleTunnels.Count(t => t.RuntimeState is not (TunnelRuntimeState.Running or TunnelRuntimeState.Starting or TunnelRuntimeState.Failed));
        var hiddenSuffix = HiddenCount > 0 ? $"（已隐藏 {HiddenCount} 条）" : "";
        Subtitle = $"共 {AllCount} 条可见隧道{hiddenSuffix} · {RunningCount} 条运行中 · 支持置顶、本机隐藏与批量控制";
        ApplyFilter(prevSelected);
    }

    private void ApplyFilter(HashSet<Guid>? preserveSelection = null)
    {
        preserveSelection ??= Tunnels.Where(x => x.IsSelected).Select(x => x.Id).ToHashSet();
        var kickMap = _accounts.ToDictionary(a => a.Id, a => a.Capabilities.SupportsKick);
        var q = SearchQuery.Trim();
        var providerFilterId = SelectedProviderFilter?.Id;

        Tunnels.Clear();
        foreach (var t in _allTunnels.OrderByDescending(x => x.IsPinned))
        {
            if (StatusFilter == "hidden")
            {
                if (!t.IsHidden) continue;
            }
            else
            {
                if (t.IsHidden) continue;
                var running = t.RuntimeState is TunnelRuntimeState.Running or TunnelRuntimeState.Starting;
                var failed = t.RuntimeState == TunnelRuntimeState.Failed;
                if (StatusFilter == "running" && !running) continue;
                if (StatusFilter == "stopped" && (running || failed)) continue;
                if (StatusFilter == "issue" && !failed && t.RemoteState != TunnelRemoteState.RemoteMissing) continue;
            }

            if (providerFilterId is { } pid && t.ProviderAccountId != pid) continue;

            if (!string.IsNullOrEmpty(q))
            {
                var matched = t.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || (t.RemoteAddress?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (t.NodeName?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (t.LocalAddress?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (t.LocalPort?.ToString().Contains(q, StringComparison.OrdinalIgnoreCase) ?? false);
                if (!matched) continue;
            }

            var row = new TunnelRowViewModel(t, kickMap.GetValueOrDefault(t.ProviderAccountId))
            {
                IsSelected = preserveSelection.Contains(t.Id)
            };
            row.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(TunnelRowViewModel.IsSelected)) UpdateSelectionState();
            };
            Tunnels.Add(row);
        }
        UpdateSelectionState();
    }

    private void UpdateSelectionState()
    {
        SelectedCount = Tunnels.Count(x => x.IsSelected);
        HasSelection = SelectedCount > 0;
    }

    [RelayCommand] private void SetStatusFilter(string filter) => StatusFilter = filter;
    [RelayCommand] private void ClearSelection() { foreach (var t in Tunnels) t.IsSelected = false; UpdateSelectionState(); }
    [RelayCommand] private Task CreateTunnelAsync() => _openEditor(null, _accounts);
    [RelayCommand] private Task EditTunnelAsync(TunnelRowViewModel row) => _openEditor(row.Model, _accounts);
    [RelayCommand] private void OpenLogs(Guid tunnelId) => _navigate("runs", tunnelId);
    [RelayCommand] private Task CopyAddressAsync(string address) => _copyText(address);

    [RelayCommand]
    private Task ToggleTunnelAsync(TunnelRowViewModel row) =>
        _runAction(
            () => row.IsRunning ? _workspace.StopTunnelAsync(row.Id) : _workspace.StartTunnelAsync(row.Id),
            row.IsRunning ? $"已停止 {row.Name} 并取消自启" : $"已启动 {row.Name}");

    [RelayCommand]
    private Task StopAutoStartAsync(TunnelRowViewModel row) =>
        _runAction(() => _workspace.StopTunnelAsync(row.Id), $"已停止 {row.Name} 的自动启动");

    [RelayCommand]
    private Task TogglePinAsync(TunnelRowViewModel row) =>
        _runAction(
            () => _workspace.SetTunnelPinnedAsync(row.Id, !row.IsPinned),
            row.IsPinned ? $"已取消置顶 {row.Name}" : $"已置顶 {row.Name}");

    [RelayCommand]
    private async Task ToggleHideAsync(TunnelRowViewModel row)
    {
        var targetHidden = !row.IsHidden;
        if (targetHidden && (row.IsRunning || row.IsPendingAutoStart))
        {
            if (!await _confirm($"隐藏「{row.Name}」将同时停止该隧道在本机的运行并取消自启，不会影响远端及其他设备。确定继续吗？"))
                return;
        }
        await _runAction(
            () => _workspace.SetTunnelHiddenAsync(row.Id, targetHidden),
            targetHidden ? $"已在本机隐藏 {row.Name}" : $"已恢复显示 {row.Name}");
    }

    [RelayCommand]
    private Task BatchHideAsync()
    {
        var ids = Tunnels.Where(x => x.IsSelected).Select(x => x.Id).ToList();
        return _runAction(async () => { await _workspace.SetTunnelsHiddenAsync(ids, true); ClearSelection(); }, $"已在本机隐藏 {ids.Count} 条隧道");
    }

    [RelayCommand]
    private Task BatchUnhideAsync()
    {
        var ids = Tunnels.Where(x => x.IsSelected).Select(x => x.Id).ToList();
        return _runAction(async () => { await _workspace.SetTunnelsHiddenAsync(ids, false); ClearSelection(); }, $"已恢复显示 {ids.Count} 条隧道");
    }

    [RelayCommand]
    private Task KickTunnelAsync(TunnelRowViewModel row) =>
        _runAction(() => _workspace.KickTunnelAsync(row.Id), $"已强制下线 {row.Name}");

    [RelayCommand]
    private async Task DeleteTunnelAsync(TunnelRowViewModel row)
    {
        if (!await _confirm($"确定删除隧道「{row.Name}」吗？")) return;
        await _runAction(() => _workspace.DeleteTunnelAsync(row.Id), $"已删除 {row.Name}");
    }

    [RelayCommand]
    private Task BatchStartAsync()
    {
        var ids = Tunnels.Where(x => x.IsSelected).Select(x => x.Id).ToList();
        return _runAction(async () => { await _workspace.StartTunnelsAsync(ids); ClearSelection(); }, $"已批量启动 {ids.Count} 条隧道");
    }

    [RelayCommand]
    private Task BatchStopAsync()
    {
        var ids = Tunnels.Where(x => x.IsSelected).Select(x => x.Id).ToList();
        return _runAction(async () => { await _workspace.StopTunnelsAsync(ids); ClearSelection(); }, $"已批量停止 {ids.Count} 条隧道");
    }

    [RelayCommand]
    private async Task BatchDeleteAsync()
    {
        var ids = Tunnels.Where(x => x.IsSelected).Select(x => x.Id).ToList();
        if (ids.Count == 0 || !await _confirm($"确定批量删除选中的 {ids.Count} 条隧道吗？")) return;
        await _runAction(async () => { await _workspace.DeleteTunnelsAsync(ids); ClearSelection(); }, $"已批量删除 {ids.Count} 条隧道");
    }
}
