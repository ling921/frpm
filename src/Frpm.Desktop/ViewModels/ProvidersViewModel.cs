using System.Collections.ObjectModel;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Frpm.Abstractions.Models;
using Frpm.Abstractions.Services;
using Frpm.Desktop.Helpers;

namespace Frpm.Desktop.ViewModels;

public sealed class ProviderAccountCardViewModel(ProviderAccountModel model)
{
    public ProviderAccountModel Model { get; } = model;
    public Guid Id => Model.Id;
    public string DisplayName => Model.DisplayName;
    public string ProviderLabel => FormatHelpers.ProviderLabel(Model.ProviderType);
    public string? UserRole => Model.UserRole;
    public bool HasRole => !string.IsNullOrWhiteSpace(Model.UserRole);
    public bool IsDisabled => !Model.Enabled;
    public string TunnelCountText => $"{Model.TunnelCount} 条隧道";
    public string LastSyncText => $"上次同步：{FormatHelpers.FormatRelativeTime(Model.LastSyncAt)}";
    public bool HasQuota => Model.TrafficLimitBytes is > 0;
    public double QuotaPercent => HasQuota
        ? Math.Min(100, Math.Round((Model.TrafficUsedBytes ?? 0) * 100.0 / Model.TrafficLimitBytes!.Value))
        : 0;
    public string QuotaText => HasQuota
        ? $"{FormatHelpers.FormatBytes(Model.TrafficUsedBytes ?? 0)} / {FormatHelpers.FormatBytes(Model.TrafficLimitBytes)}"
        : "";
    public string BandwidthText => Model.BandwidthLimitBytes is > 0
        ? $"带宽上限：{FormatHelpers.FormatBandwidth(Model.BandwidthLimitBytes)}"
        : "";
    public bool HasBandwidth => !string.IsNullOrWhiteSpace(BandwidthText);
    public string? ErrorMessage => Model.LastSyncSucceeded == false ? Model.LastSyncMessage : null;
    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);
    public IBrush StatusBrush => Model.LastSyncSucceeded == false
        ? Brushes.Crimson
        : Model.Enabled ? Brushes.ForestGreen : Brushes.Gray;
}

public sealed partial class ProvidersViewModel : ViewModelBase
{
    private readonly IFrpmWorkspace _workspace;
    private readonly Func<Func<Task>, string?, Task> _runAction;
    private readonly Func<ProviderAccountModel?, Task> _openEditor;
    private readonly Func<string, Task<bool>> _confirm;

    [ObservableProperty] private bool _isEmpty;

    public ObservableCollection<ProviderAccountCardViewModel> Accounts { get; } = [];

    public ProvidersViewModel(
        IFrpmWorkspace workspace,
        Func<Func<Task>, string?, Task> runAction,
        Func<ProviderAccountModel?, Task> openEditor,
        Func<string, Task<bool>> confirm)
    {
        _workspace = workspace;
        _runAction = runAction;
        _openEditor = openEditor;
        _confirm = confirm;
    }

    public override async Task RefreshAsync(CancellationToken ct = default)
    {
        var accounts = await _workspace.GetAccountsAsync(ct);
        Accounts.Clear();
        foreach (var acc in accounts) Accounts.Add(new ProviderAccountCardViewModel(acc));
        IsEmpty = Accounts.Count == 0;
    }

    [RelayCommand] private Task AddAccountAsync() => _openEditor(null);
    [RelayCommand] private Task EditAccountAsync(ProviderAccountCardViewModel card) => _openEditor(card.Model);
    [RelayCommand]
    private Task SyncAccountAsync(ProviderAccountCardViewModel card) =>
        _runAction(() => _workspace.SyncAccountAsync(card.Id), $"已同步 {card.DisplayName}");

    [RelayCommand]
    private async Task DeleteAccountAsync(ProviderAccountCardViewModel card)
    {
        if (!await _confirm($"确定删除供应商账号「{card.DisplayName}」及其本地记录吗？")) return;
        await _runAction(() => _workspace.DeleteAccountAsync(card.Id), $"已删除 {card.DisplayName}");
    }
}
