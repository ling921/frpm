using System.Collections.ObjectModel;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Frpm.Abstractions.Models;
using Frpm.Abstractions.Services;
using Frpm.Desktop.Helpers;
using Frpm.Domain.Enums;

namespace Frpm.Desktop.ViewModels;

public sealed partial class TunnelRowViewModel(TunnelModel model, bool supportsKick) : ObservableObject
{
    [ObservableProperty] private bool _isSelected;
    public TunnelModel Model { get; } = model;
    public Guid Id => model.Id;
    public string Name => model.Name;
    public string TypeBadge => model.Type.ToUpperInvariant();
    public string MetaText => $"{model.ProviderAccountName} · {model.NodeName ?? model.NodeId ?? "未指定节点"}";
    public IReadOnlyList<string> PublicAddresses => FormatHelpers.PublicAddresses(model);
    public string PublicAddress => FormatHelpers.PublicAddress(model);
    public bool HasPublicAddress => PublicAddresses.Count > 0;
    public string LocalEndpoint => FormatHelpers.LocalEndpoint(model);
    public string StatusLabel => FormatHelpers.RuntimeLabel(model.RuntimeState);
    public bool IsRunning => model.RuntimeState is TunnelRuntimeState.Running or TunnelRuntimeState.Starting;
    public bool IsFailed => model.RuntimeState == TunnelRuntimeState.Failed;
    public string ToggleLabel => IsRunning ? "停止" : "启动";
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
        TunnelRuntimeState.Running => Brushes.ForestGreen,
        TunnelRuntimeState.Starting or TunnelRuntimeState.Stopping => Brushes.DarkOrange,
        TunnelRuntimeState.Failed => Brushes.Crimson,
        _ => Brushes.Gray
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
    [ObservableProperty] private int _selectedCount;
    [ObservableProperty] private bool _hasSelection;
    [ObservableProperty] private bool _canCreate;
    [ObservableProperty] private string _subtitle = "共 0 条隧道";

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
    partial void OnStatusFilterChanged(string value) => ApplyFilter();

    public override async Task RefreshAsync(CancellationToken ct = default)
    {
        var prevSelected = Tunnels.Where(x => x.IsSelected).Select(x => x.Id).ToHashSet();
        _accounts = (await _workspace.GetAccountsAsync(ct)).ToList();
        _allTunnels = (await _workspace.GetTunnelsAsync(ct)).ToList();
        CanCreate = _accounts.Count > 0;
        Subtitle = $"共 {_allTunnels.Count} 条隧道 · 支持搜索、批量控制与一键复制地址";
        ApplyFilter(prevSelected);
    }

    private void ApplyFilter(HashSet<Guid>? preserveSelection = null)
    {
        preserveSelection ??= Tunnels.Where(x => x.IsSelected).Select(x => x.Id).ToHashSet();
        var kickMap = _accounts.ToDictionary(a => a.Id, a => a.Capabilities.SupportsKick);
        var q = SearchQuery.Trim();

        Tunnels.Clear();
        foreach (var t in _allTunnels)
        {
            var running = t.RuntimeState is TunnelRuntimeState.Running or TunnelRuntimeState.Starting;
            var failed = t.RuntimeState == TunnelRuntimeState.Failed;
            if (StatusFilter == "running" && !running) continue;
            if (StatusFilter == "stopped" && (running || failed)) continue;
            if (StatusFilter == "issue" && !failed && t.RemoteState != TunnelRemoteState.RemoteMissing) continue;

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
            row.IsRunning ? $"已停止 {row.Name}" : $"已启动 {row.Name}");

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
