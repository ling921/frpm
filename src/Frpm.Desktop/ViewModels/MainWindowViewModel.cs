using System.Collections.ObjectModel;
using System.Reflection;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Frpm.Abstractions.Models;
using Frpm.Abstractions.Services;
using Frpm.Desktop.Helpers;
using Frpm.Domain.Enums;

namespace Frpm.Desktop.ViewModels;

public sealed record CommandPaletteItem(string Title, string Subtitle, string Kind, Action Execute);

public sealed partial class MainWindowViewModel : ObservableObject
{
    private readonly IFrpmWorkspace _workspace;
    private readonly Action<UserPreferencesModel> _applyTheme;
    private CancellationTokenSource? _toastCts;

    [ObservableProperty] private string _activePageKey = "overview";
    [ObservableProperty] private string _pageTitle = "概览";
    [ObservableProperty] private ViewModelBase _currentPage;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private string _statusMessage = "";
    [ObservableProperty] private bool _hasStatusMessage;
    [ObservableProperty] private bool _isErrorStatus;
    [ObservableProperty] private bool _isSidebarCollapsed;
    [ObservableProperty] private string _versionTag = ResolveAssemblyVersionTag();
    [ObservableProperty] private bool _isDarkMode;
    private UserPreferencesModel? _currentPreferences;

    public string ThemeToggleLabel => IsDarkMode ? "切换浅色" : "切换深色";

    // Command Palette (Ctrl+K)
    [ObservableProperty] private bool _isPaletteOpen;
    [ObservableProperty] private string _paletteQuery = "";
    public ObservableCollection<CommandPaletteItem> PaletteItems { get; } = [];
    private List<TunnelModel> _cachedTunnels = [];

    public OverviewViewModel Overview { get; }
    public TunnelsViewModel Tunnels { get; }
    public ProvidersViewModel Providers { get; }
    public CliPackagesViewModel CliPackages { get; }
    public RunsViewModel Runs { get; }
    public SettingsViewModel Settings { get; }

    public bool IsOverviewActive => ActivePageKey == "overview";
    public bool IsTunnelsActive => ActivePageKey == "tunnels";
    public bool IsProvidersActive => ActivePageKey == "providers";
    public bool IsCliActive => ActivePageKey == "cli";
    public bool IsRunsActive => ActivePageKey == "runs";
    public bool IsSettingsActive => ActivePageKey == "settings";

    public MainWindowViewModel(
        IFrpmWorkspace workspace,
        string dataDirectory,
        Action<UserPreferencesModel> applyTheme,
        Func<string, Task> copyText,
        Func<TunnelModel?, IReadOnlyList<ProviderAccountModel>, Task> openTunnelEditor,
        Func<ProviderAccountModel?, Task> openProviderEditor,
        Func<bool, Task> openCliInstallDialog,
        Func<Guid, Task> exportLog,
        Func<string, Task<bool>> confirm)
    {
        _workspace = workspace;
        _applyTheme = applyTheme;

        Overview = new OverviewViewModel(workspace, Navigate, RunActionAsync, copyText);
        Tunnels = new TunnelsViewModel(workspace, Navigate, RunActionAsync, copyText, openTunnelEditor, confirm);
        Providers = new ProvidersViewModel(workspace, RunActionAsync, openProviderEditor, confirm);
        CliPackages = new CliPackagesViewModel(workspace, RunActionAsync, openCliInstallDialog, confirm);
        Runs = new RunsViewModel(workspace, RunActionAsync, copyText, exportLog, confirm);
        Settings = new SettingsViewModel(workspace, dataDirectory, RunActionAsync, copyText, prefs =>
        {
            _currentPreferences = prefs;
            IsDarkMode = string.Equals(prefs.ThemeMode, "dark", StringComparison.OrdinalIgnoreCase);
            OnPropertyChanged(nameof(ThemeToggleLabel));
            applyTheme(prefs);
        });

        _currentPage = Overview;
    }

    partial void OnActivePageKeyChanged(string value)
    {
        OnPropertyChanged(nameof(IsOverviewActive));
        OnPropertyChanged(nameof(IsTunnelsActive));
        OnPropertyChanged(nameof(IsProvidersActive));
        OnPropertyChanged(nameof(IsCliActive));
        OnPropertyChanged(nameof(IsRunsActive));
        OnPropertyChanged(nameof(IsSettingsActive));
    }

    partial void OnPaletteQueryChanged(string value) => RebuildPaletteItems();

    public async Task InitializeAsync()
    {
        try
        {
            var prefs = await _workspace.GetPreferencesAsync();
            _currentPreferences = prefs;
            IsDarkMode = string.Equals(prefs.ThemeMode, "dark", StringComparison.OrdinalIgnoreCase);
            OnPropertyChanged(nameof(ThemeToggleLabel));
            _applyTheme(prefs);
        }
        catch
        {
            // ignore theme init errors
        }
        try
        {
            var settings = await _workspace.GetSettingsAsync();
            if (!string.IsNullOrWhiteSpace(settings.ApplicationVersion))
            {
                VersionTag = FormatShortVersionTag(settings.ApplicationVersion);
            }
        }
        catch
        {
            // keep assembly version fallback
        }
        await RefreshCurrentPageAsync();
    }

    private static string ResolveAssemblyVersionTag()
    {
        var ver = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? Assembly.GetExecutingAssembly().GetName().Version?.ToString(3)
            ?? "2.0.3";
        return FormatShortVersionTag(ver);
    }

    private static string FormatShortVersionTag(string rawVersion)
    {
        var v = rawVersion.Trim();
        var plus = v.IndexOf('+');
        if (plus > 0) v = v[..plus];
        var space = v.IndexOf(' ');
        if (space > 0) v = v[..space];
        return v.StartsWith('v') ? v : $"v{v}";
    }

    [RelayCommand]
    private async Task ToggleQuickThemeAsync()
    {
        var nextMode = IsDarkMode ? "light" : "dark";
        var current = _currentPreferences ?? new UserPreferencesModel("auto", "#4f46e5", "#52606d", "#6366f1", "#a1a1aa");
        try
        {
            var saved = await _workspace.SavePreferencesAsync(new SaveUserPreferencesRequest(
                nextMode,
                current.ThemeLightPrimaryColor,
                current.ThemeLightSecondaryColor,
                current.ThemeDarkPrimaryColor,
                current.ThemeDarkSecondaryColor));
            _currentPreferences = saved;
            IsDarkMode = nextMode == "dark";
            OnPropertyChanged(nameof(ThemeToggleLabel));
            _applyTheme(saved);
            if (ActivePageKey == "settings") await Settings.RefreshAsync();
        }
        catch (Exception ex)
        {
            ReportError(ex);
        }
    }

    public void Navigate(string key, object? parameter = null)
    {
        ActivePageKey = key;
        (PageTitle, CurrentPage) = key switch
        {
            "tunnels" => ("隧道", (ViewModelBase)Tunnels),
            "providers" => ("供应商账号", (ViewModelBase)Providers),
            "cli" => ("CLI 版本", (ViewModelBase)CliPackages),
            "runs" => ("运行日志", (ViewModelBase)Runs),
            "settings" => ("设置", (ViewModelBase)Settings),
            _ => ("概览", (ViewModelBase)Overview)
        };

        _ = NavigateAndRefreshAsync(parameter);
    }

    private async Task NavigateAndRefreshAsync(object? parameter)
    {
        await RefreshCurrentPageAsync();
        if (ActivePageKey == "runs")
        {
            if (parameter is Guid tunnelId) Runs.FocusTunnel(tunnelId);
            else if (parameter is string s && s.StartsWith("run:", StringComparison.Ordinal) && Guid.TryParse(s[4..], out var runId))
                Runs.FocusRun(runId);
        }
    }

    [RelayCommand] private void SelectPage(string key) => Navigate(key);
    [RelayCommand] private void ToggleSidebar() => IsSidebarCollapsed = !IsSidebarCollapsed;
    [RelayCommand] private void DismissStatus() { HasStatusMessage = false; StatusMessage = ""; }

    [RelayCommand]
    public async Task OpenPaletteAsync()
    {
        PaletteQuery = "";
        IsPaletteOpen = true;
        try { _cachedTunnels = (await _workspace.GetTunnelsAsync()).ToList(); } catch { }
        RebuildPaletteItems();
    }

    [RelayCommand] public void ClosePalette() => IsPaletteOpen = false;

    private void RebuildPaletteItems()
    {
        var q = PaletteQuery.Trim();
        PaletteItems.Clear();

        foreach (var t in _cachedTunnels.Where(x => !x.IsHidden && (string.IsNullOrEmpty(q)
            || x.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
            || (x.RemoteAddress?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false))).Take(5))
        {
            var running = t.RuntimeState is TunnelRuntimeState.Running or TunnelRuntimeState.Starting;
            var addr = FormatHelpers.PublicAddress(t);
            PaletteItems.Add(new CommandPaletteItem(
                $"{(running ? "停止" : "启动")}隧道：{t.Name}",
                $"{FormatHelpers.ProviderLabel(t.ProviderType)} · {addr}",
                "隧道",
                () =>
                {
                    ClosePalette();
                    _ = RunActionAsync(
                        () => running ? _workspace.StopTunnelAsync(t.Id) : _workspace.StartTunnelAsync(t.Id),
                        running ? $"已停止 {t.Name}" : $"已启动 {t.Name}");
                }));
        }

        (string Key, string Label, string Keywords)[] pages =
        [
            ("overview", "前往 概览", "overview dashboard 概览 首页"),
            ("tunnels", "前往 隧道管理", "tunnels 隧道"),
            ("providers", "前往 供应商账号", "providers 供应商"),
            ("cli", "前往 CLI 版本", "cli frpc 版本"),
            ("runs", "前往 运行日志", "runs logs 日志"),
            ("settings", "前往 系统设置", "settings 设置 主题")
        ];
        foreach (var p in pages)
        {
            if (string.IsNullOrEmpty(q) || p.Label.Contains(q, StringComparison.OrdinalIgnoreCase) || p.Keywords.Contains(q, StringComparison.OrdinalIgnoreCase))
            {
                PaletteItems.Add(new CommandPaletteItem(p.Label, "页面导航", "导航", () => { ClosePalette(); Navigate(p.Key); }));
            }
        }

        if (string.IsNullOrEmpty(q) || "同步全部 sync".Contains(q, StringComparison.OrdinalIgnoreCase))
        {
            PaletteItems.Add(new CommandPaletteItem("立即同步全部供应商", "触发后台同步", "动作", () =>
            {
                ClosePalette();
                _ = RunActionAsync(() => _workspace.SyncAllAsync(), "已触发全量同步");
            }));
        }
    }

    public async Task RefreshCurrentPageAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            await CurrentPage.RefreshAsync();
        }
        catch (Exception ex)
        {
            ReportError(ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task RunActionAsync(Func<Task> action, string? successMessage = null)
    {
        IsBusy = true;
        try
        {
            await action();
            if (!string.IsNullOrWhiteSpace(successMessage)) ShowStatus(successMessage, isError: false);
            await CurrentPage.RefreshAsync();
        }
        catch (Exception ex)
        {
            ReportError(ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    public void ShowStatus(string message, bool isError)
    {
        _toastCts?.Cancel();
        _toastCts?.Dispose();
        _toastCts = null;

        StatusMessage = message;
        IsErrorStatus = isError;
        HasStatusMessage = !string.IsNullOrWhiteSpace(message);

        if (HasStatusMessage && !isError)
        {
            var cts = new CancellationTokenSource();
            _toastCts = cts;
            _ = AutoDismissToastAsync(cts.Token);
        }
    }

    private async Task AutoDismissToastAsync(CancellationToken ct)
    {
        try
        {
            await Task.Delay(3500, ct);
            if (!ct.IsCancellationRequested)
            {
                HasStatusMessage = false;
                StatusMessage = "";
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    public void ReportError(Exception ex) => ShowStatus($"操作失败：{ex.Message}", isError: true);
}
