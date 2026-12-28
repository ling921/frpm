using Avalonia.Media;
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
    private readonly Func<string, Task> _copyText;
    private readonly Action<UserPreferencesModel> _applyTheme;
    private readonly DesktopStartupManager _startupManager = new();
    private bool _syncingColors;

    [ObservableProperty] private string _themeMode = "auto";
    [ObservableProperty] private string _lightPrimaryColor = "#4f46e5";
    [ObservableProperty] private string _darkPrimaryColor = "#6366f1";
    [ObservableProperty] private string _lightSecondaryColor = "#52606d";
    [ObservableProperty] private string _darkSecondaryColor = "#a1a1aa";
    [ObservableProperty] private Color _lightAccentColor = Color.Parse("#4f46e5");
    [ObservableProperty] private Color _darkAccentColor = Color.Parse("#6366f1");

    [ObservableProperty] private string _syncIntervalText = "60";
    [ObservableProperty] private string _appVersion = "—";
    [ObservableProperty] private string _osInfo = "—";
    [ObservableProperty] private string _frameworkInfo = "—";
    [ObservableProperty] private string _uptimeInfo = "—";
    [ObservableProperty] private string _dataDirPath = "";
    [ObservableProperty] private bool _startWithWindows;
    [ObservableProperty] private bool _supportsAutostart;

    public bool IsAutoTheme => string.Equals(ThemeMode, "auto", StringComparison.OrdinalIgnoreCase);
    public bool IsLightTheme => string.Equals(ThemeMode, "light", StringComparison.OrdinalIgnoreCase);
    public bool IsDarkTheme => string.Equals(ThemeMode, "dark", StringComparison.OrdinalIgnoreCase);

    public bool IsIndigoPreset => IsPresetActive("#4f46e5", "#6366f1");
    public bool IsBluePreset => IsPresetActive("#2563eb", "#3b82f6");
    public bool IsEmeraldPreset => IsPresetActive("#059669", "#10b981");
    public bool IsVioletPreset => IsPresetActive("#7c3aed", "#8b5cf6");
    public bool IsRosePreset => IsPresetActive("#e11d48", "#f43f5e");

    public SettingsViewModel(
        IFrpmWorkspace workspace,
        string dataDirectory,
        Func<Func<Task>, string?, Task> runAction,
        Func<string, Task> copyText,
        Action<UserPreferencesModel> applyTheme)
    {
        _workspace = workspace;
        _dataDirectory = dataDirectory;
        _runAction = runAction;
        _copyText = copyText;
        _applyTheme = applyTheme;
        DataDirPath = dataDirectory;
        SupportsAutostart = _startupManager.IsSupported;
    }

    private bool IsPresetActive(string light, string dark) =>
        string.Equals(LightPrimaryColor.Trim(), light, StringComparison.OrdinalIgnoreCase) &&
        string.Equals(DarkPrimaryColor.Trim(), dark, StringComparison.OrdinalIgnoreCase);

    private void NotifyPresetStates()
    {
        OnPropertyChanged(nameof(IsIndigoPreset));
        OnPropertyChanged(nameof(IsBluePreset));
        OnPropertyChanged(nameof(IsEmeraldPreset));
        OnPropertyChanged(nameof(IsVioletPreset));
        OnPropertyChanged(nameof(IsRosePreset));
    }

    private void PreviewAppearance()
    {
        _applyTheme(new UserPreferencesModel(
            ThemeMode,
            LightPrimaryColor,
            LightSecondaryColor,
            DarkPrimaryColor,
            DarkSecondaryColor));
    }

    partial void OnThemeModeChanged(string value)
    {
        OnPropertyChanged(nameof(IsAutoTheme));
        OnPropertyChanged(nameof(IsLightTheme));
        OnPropertyChanged(nameof(IsDarkTheme));
    }

    partial void OnLightPrimaryColorChanged(string value)
    {
        NotifyPresetStates();
        if (_syncingColors) return;
        if (Color.TryParse(value, out var parsed))
        {
            _syncingColors = true;
            LightAccentColor = parsed;
            _syncingColors = false;
            PreviewAppearance();
        }
    }

    partial void OnDarkPrimaryColorChanged(string value)
    {
        NotifyPresetStates();
        if (_syncingColors) return;
        if (Color.TryParse(value, out var parsed))
        {
            _syncingColors = true;
            DarkAccentColor = parsed;
            _syncingColors = false;
            PreviewAppearance();
        }
    }

    partial void OnLightAccentColorChanged(Color value)
    {
        if (_syncingColors) return;
        _syncingColors = true;
        LightPrimaryColor = $"#{value.R:x2}{value.G:x2}{value.B:x2}";
        _syncingColors = false;
        NotifyPresetStates();
        PreviewAppearance();
    }

    partial void OnDarkAccentColorChanged(Color value)
    {
        if (_syncingColors) return;
        _syncingColors = true;
        DarkPrimaryColor = $"#{value.R:x2}{value.G:x2}{value.B:x2}";
        _syncingColors = false;
        NotifyPresetStates();
        PreviewAppearance();
    }

    public override async Task RefreshAsync(CancellationToken ct = default)
    {
        var prefs = await _workspace.GetPreferencesAsync(ct);
        _syncingColors = true;
        ThemeMode = prefs.ThemeMode;
        LightPrimaryColor = prefs.ThemeLightPrimaryColor;
        DarkPrimaryColor = prefs.ThemeDarkPrimaryColor;
        LightSecondaryColor = prefs.ThemeLightSecondaryColor;
        DarkSecondaryColor = prefs.ThemeDarkSecondaryColor;
        if (Color.TryParse(LightPrimaryColor, out var lc)) LightAccentColor = lc;
        if (Color.TryParse(DarkPrimaryColor, out var dc)) DarkAccentColor = dc;
        _syncingColors = false;
        NotifyPresetStates();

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
    private void SetThemeMode(string mode)
    {
        ThemeMode = mode;
        PreviewAppearance();
    }

    [RelayCommand]
    private void ApplyAccentPreset(string pair)
    {
        var parts = pair.Split('|');
        if (parts.Length == 2)
        {
            _syncingColors = true;
            LightPrimaryColor = parts[0];
            DarkPrimaryColor = parts[1];
            if (Color.TryParse(parts[0], out var lc)) LightAccentColor = lc;
            if (Color.TryParse(parts[1], out var dc)) DarkAccentColor = dc;
            _syncingColors = false;
            NotifyPresetStates();
            PreviewAppearance();
        }
    }

    [RelayCommand]
    private void ResetAppearance()
    {
        ThemeMode = "auto";
        ApplyAccentPreset("#4f46e5|#6366f1");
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
    [RelayCommand] private void OpenUrl(string url) => DesktopShell.OpenUrl(url);
    [RelayCommand] private Task CopyTextAsync(string text) => _copyText(text);
}
