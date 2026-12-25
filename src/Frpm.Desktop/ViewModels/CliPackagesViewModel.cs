using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Frpm.Abstractions.Models;
using Frpm.Abstractions.Services;
using Frpm.Desktop.Helpers;

namespace Frpm.Desktop.ViewModels;

public sealed class CliGuideCardViewModel(ProviderCliDownloadGuide guide, CliDownloadRecommendation recommendation)
{
    public string ProviderLabel { get; } = FormatHelpers.ProviderLabel(guide.ProviderType);
    public string OfficialUrl { get; } = guide.OfficialDownloadUrl;
    public string RecommendationText { get; } = recommendation.IsSupported
        ? $"推荐：{recommendation.RecommendedDisplayText}"
        : recommendation.Message ?? "请前往官方下载页选择对应平台";
    public string? ExpectedFileName { get; } = recommendation.ExpectedFileName;
    public bool HasFileName => !string.IsNullOrWhiteSpace(ExpectedFileName);
}

public sealed class CliPackageRowViewModel(CliPackageModel model)
{
    public CliPackageModel Model { get; } = model;
    public Guid Id => model.Id;
    public string ProviderLabel => FormatHelpers.ProviderLabel(model.ProviderType);
    public string Version => model.Version;
    public bool IsActive => model.IsActive;
    public bool CanManage => !model.IsActive;
    public string PlatformText => $"{model.OperatingSystem}/{model.Architecture}";
    public string ShaShort => string.IsNullOrWhiteSpace(model.Sha256) ? "—" : $"{model.Sha256[..Math.Min(12, model.Sha256.Length)]}…";
    public string InstalledAtText => model.InstalledAt.ToLocalTime().ToString("MM-dd HH:mm");
}

public sealed partial class CliPackagesViewModel : ViewModelBase
{
    private readonly IFrpmWorkspace _workspace;
    private readonly Func<Func<Task>, string?, Task> _runAction;
    private readonly Func<bool, Task> _openInstallDialog;
    private readonly Func<string, Task<bool>> _confirm;

    [ObservableProperty] private string _platformBanner = "正在检测平台...";
    [ObservableProperty] private bool _isEmpty;

    public ObservableCollection<CliGuideCardViewModel> Guides { get; } = [];
    public ObservableCollection<CliPackageRowViewModel> Packages { get; } = [];

    public CliPackagesViewModel(
        IFrpmWorkspace workspace,
        Func<Func<Task>, string?, Task> runAction,
        Func<bool, Task> openInstallDialog,
        Func<string, Task<bool>> confirm)
    {
        _workspace = workspace;
        _runAction = runAction;
        _openInstallDialog = openInstallDialog;
        _confirm = confirm;
    }

    public override async Task RefreshAsync(CancellationToken ct = default)
    {
        var settings = await _workspace.GetSettingsAsync(ct);
        var packages = await _workspace.GetPackagesAsync(ct);

        PlatformBanner = $"当前本机平台：{settings.OperatingSystem} / {settings.Architecture}";

        Guides.Clear();
        foreach (var guide in BuiltInCliDownloadCatalog.All)
        {
            var rec = BuiltInCliDownloadCatalog.Recommend(guide.ProviderType, settings.OperatingSystem, settings.Architecture);
            Guides.Add(new CliGuideCardViewModel(guide, rec));
        }

        Packages.Clear();
        foreach (var pkg in packages) Packages.Add(new CliPackageRowViewModel(pkg));
        IsEmpty = Packages.Count == 0;
    }

    [RelayCommand] private void OpenOfficialUrl(string url) => DesktopShell.OpenUrl(url);
    [RelayCommand] private Task InstallFromUrlAsync() => _openInstallDialog(true);
    [RelayCommand] private Task UploadLocalFileAsync() => _openInstallDialog(false);

    [RelayCommand]
    private Task ActivateAsync(CliPackageRowViewModel row) =>
        _runAction(() => _workspace.ActivateCliAsync(row.Id), $"已激活 {row.ProviderLabel} {row.Version}");

    [RelayCommand]
    private async Task DeleteAsync(CliPackageRowViewModel row)
    {
        if (!await _confirm($"确定删除 {row.ProviderLabel} {row.Version} 吗？")) return;
        await _runAction(() => _workspace.DeleteCliAsync(row.Id), $"已删除 {row.ProviderLabel} {row.Version}");
    }
}
