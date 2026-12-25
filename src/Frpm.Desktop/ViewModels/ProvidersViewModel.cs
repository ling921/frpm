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
    public Guid Id => model.Id;
    public string DisplayName => model.DisplayName;
    public string ProviderLabel => FormatHelpers.ProviderLabel(model.ProviderType);
    public string? UserRole => model.UserRole;
    public bool HasRole => !string.IsNullOrWhiteSpace(model.UserRole);
    public bool IsDisabled => !model.Enabled;
    public string TunnelCountText => $"{model.TunnelCount} 条隧道";
    public string LastSyncText => $"上次同步：{FormatHelpers.FormatRelativeTime(model.LastSyncAt)}";
    public bool HasQuota => model.TrafficLimitBytes is > 0;
    public double QuotaPercent => HasQuota
        ? Math.Min(100, Math.Round((model.TrafficUsedBytes ?? 0) * 100.0 / model.TrafficLimitBytes!.Value))
        : 0;
    public string QuotaText => HasQuota
        ? $"{FormatHelpers.FormatBytes(model.TrafficUsedBytes ?? 0)} / {FormatHelpers.FormatBytes(model.TrafficLimitBytes)}"
        : "";
    public string BandwidthText => model.BandwidthLimitBytes is > 0
        ? $"带宽上限：{FormatHelpers.FormatBandwidth(model.BandwidthLimitBytes)}"
        : "";
    public bool HasBandwidth => !string.IsNullOrWhiteSpace(BandwidthText);
    public string? ErrorMessage => model.LastSyncSucceeded == false ? model.LastSyncMessage : null;
    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);
    public IBrush StatusBrush => model.LastSyncSucceeded == false
        ? Brushes.Crimson
        : model.Enabled ? Brushes.ForestGreen : Brushes.Gray;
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
    [RelayCommand] private Task SyncAccountAsync(ProviderAccountCardViewModel card) =>
        _runAction(() => _workspace.SyncAccountAsync(card.Id), $"已同步 {card.DisplayName}");

    [RelayCommand]
    private async Task DeleteAccountAsync(ProviderAccountCardViewModel card)
    {
        if (!await _confirm($"确定删除供应商账号「{card.DisplayName}」及其本地记录吗？")) return;
        await _runAction(() => _workspace.DeleteAccountAsync(card.Id), $"已删除 {card.DisplayName}");
    }
}
