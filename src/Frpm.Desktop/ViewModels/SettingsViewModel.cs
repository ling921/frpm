using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Frpm.Abstractions.Models;
using Frpm.Abstractions.Services;
using Frpm.Desktop.Helpers;

namespace Frpm.Desktop.ViewModels;

public sealed partial class SettingsViewModel : ViewModelBase
{
    private readonly IFrpmWorkspace _workspace;
    private readonly string _dataDirectory;
    private readonly Func<Func<Task>, string?, Task> _runAction;
    private readonly Action<UserPreferencesModel> _applyTheme;
    private readonly DesktopStartupManager _startupManager = new();

    public IReadOnlyList<string> ThemeModes { get; } = ["auto", "light", "dark"];

    [ObservableProperty] private string _themeMode = "auto";
    [ObservableProperty] private string _lightPrimaryColor = "#4f46e5";
    [ObservableProperty] private string _darkPrimaryColor = "#6366f1";
    [ObservableProperty] private string _lightSecondaryColor = "#52606d";
    [ObservableProperty] private string _darkSecondaryColor = "#a1a1aa";

    [ObservableProperty] private string _syncIntervalText = "60";
    [ObservableProperty] private string _appVersion = "—";
    [ObservableProperty] private string _osInfo = "—";
    [ObservableProperty] private string _frameworkInfo = "—";
    [ObservableProperty] private string _uptimeInfo = "—";
    [ObservableProperty] private string _dataDirPath = "";
    [ObservableProperty] private bool _startWithWindows;
    [ObservableProperty] private bool _supportsAutostart;

    public SettingsViewModel(
        IFrpmWorkspace workspace,
        string dataDirectory,
        Func<Func<Task>, string?, Task> runAction,
        Action<UserPreferencesModel> applyTheme)
    {
        _workspace = workspace;
        _dataDirectory = dataDirectory;
        _runAction = runAction;
        _applyTheme = applyTheme;
        DataDirPath = dataDirectory;
        SupportsAutostart = _startupManager.IsSupported;
    }

    public override async Task RefreshAsync(CancellationToken ct = default)
    {
        var prefs = await _workspace.GetPreferencesAsync(ct);
        ThemeMode = prefs.ThemeMode;
        LightPrimaryColor = prefs.ThemeLightPrimaryColor;
        DarkPrimaryColor = prefs.ThemeDarkPrimaryColor;
        LightSecondaryColor = prefs.ThemeLightSecondaryColor;
        DarkSecondaryColor = prefs.ThemeDarkSecondaryColor;

        var settings = await _workspace.GetSettingsAsync(ct);
        SyncIntervalText = settings.ProviderSyncIntervalSeconds.ToString();
        AppVersion = settings.ApplicationVersion;
        OsInfo = $"{settings.OperatingSystem} ({settings.Architecture}) · {settings.OperatingSystemDescription}";
        FrameworkInfo = settings.FrameworkDescription;
        UptimeInfo = FormatHelpers.FormatUptime(settings.UptimeSeconds);

        if (_startupManager.IsSupported)
        {
            StartWithWindows = await _startupManager.IsEnabledAsync();
        }
    }

    [RelayCommand]
    private void ApplyAccentPreset(string pair)
    {
        var parts = pair.Split('|');
        if (parts.Length == 2)
        {
            LightPrimaryColor = parts[0];
            DarkPrimaryColor = parts[1];
        }
    }

    [RelayCommand]
    private Task SaveAppearanceAsync() => _runAction(async () =>
    {
        var saved = await _workspace.SavePreferencesAsync(new SaveUserPreferencesRequest(
            ThemeMode,
            LightPrimaryColor,
            LightSecondaryColor,
            DarkPrimaryColor,
            DarkSecondaryColor));
        _applyTheme(saved);
    }, "外观设置已保存");

    [RelayCommand]
    private Task SaveSyncIntervalAsync() => _runAction(async () =>
    {
        if (!int.TryParse(SyncIntervalText.Trim(), out var seconds))
            throw new InvalidOperationException("请输入有效的同步间隔秒数（15–3600）。");
        await _workspace.SaveSettingsAsync(seconds);
    }, "同步策略已保存");

    [RelayCommand]
    private Task SyncNowAsync() => _runAction(() => _workspace.SyncAllAsync(), "已触发立即同步");

    [RelayCommand]
    private Task ToggleAutostartAsync() => _runAction(async () =>
    {
        if (_startupManager.IsSupported)
        {
            await _startupManager.SetEnabledAsync(StartWithWindows);
        }
    }, StartWithWindows ? "已开启开机自启" : "已关闭开机自启");

    [RelayCommand] private void OpenDataDir() => DesktopShell.OpenDirectory(_dataDirectory);
    [RelayCommand] private void OpenLogsDir() => DesktopShell.OpenDirectory(Path.Combine(_dataDirectory, "logs"));
}
