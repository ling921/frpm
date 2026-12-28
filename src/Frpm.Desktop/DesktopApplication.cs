using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using FluentAvalonia.Styling;
using Frpm.Abstractions.Services;
using Frpm.Application;
using Microsoft.Extensions.DependencyInjection;

namespace Frpm.Desktop;

internal sealed class DesktopApplication : Avalonia.Application
{
    private static FluentAvaloniaTheme? _fluentTheme;
    private TrayIcon? _tray;
    private MainWindow? _window;
    private bool _exiting;
    private bool _supportsTray;
    private bool _initialized;
    internal static Color AccentColor { get; private set; } = Color.Parse("#4F46E5");

    public override void Initialize()
    {
        _fluentTheme = new FluentAvaloniaTheme
        {
            PreferSystemTheme = false,
            PreferUserAccentColor = false,
            UseSystemFontOnWindows = true
        };
        _fluentTheme.CustomAccentColor = AccentColor;
        ApplyThemeResources(this, "#4F46E5", "#6366F1");
        Styles.Add(_fluentTheme);
        Styles.Add(new StyleInclude(new Uri("avares://Frpm.Desktop/"))
        {
            Source = new Uri("avares://Avalonia.Controls.ColorPicker/Themes/Fluent/Fluent.xaml")
        });
        Styles.Add(new StyleInclude(new Uri("avares://Frpm.Desktop/"))
        {
            Source = new Uri("avares://Frpm.Desktop/Themes/ModernTheme.axaml")
        });
    }

    internal static void ApplyThemeResources(Avalonia.Application app, string lightAccentHex, string darkAccentHex, bool isDark = false)
    {
        var lightAccent = TryParseColor(lightAccentHex, Color.Parse("#4F46E5"));
        var darkAccent = TryParseColor(darkAccentHex, Color.Parse("#6366F1"));
        AccentColor = isDark ? darkAccent : lightAccent;
        if (_fluentTheme is not null) _fluentTheme.CustomAccentColor = AccentColor;

        app.Resources.ThemeDictionaries[ThemeVariant.Light] = BuildPalette(
            canvas: "#F3F4F6",
            surface: "#FFFFFF",
            subtle: "#F1F3F5",
            border: "#E2E5EA",
            ink: "#09090B",
            secondaryInk: "#52525B",
            muted: "#71717A",
            accent: lightAccent);

        app.Resources.ThemeDictionaries[ThemeVariant.Dark] = BuildPalette(
            canvas: "#09090B",
            surface: "#121215",
            subtle: "#1A1A1F",
            border: "#27272A",
            ink: "#FAFAFA",
            secondaryInk: "#A1A1AA",
            muted: "#71717A",
            accent: darkAccent);
    }

    internal static void SetAccent(string lightAccentHex, string darkAccentHex, bool isDark = false)
    {
        if (Current is { } app)
        {
            ApplyThemeResources(app, lightAccentHex, darkAccentHex, isDark);
        }
    }

    private static ResourceDictionary BuildPalette(
        string canvas,
        string surface,
        string subtle,
        string border,
        string ink,
        string secondaryInk,
        string muted,
        Color accent)
    {
        var accentSoft = Color.FromArgb(28, accent.R, accent.G, accent.B);
        return new ResourceDictionary
        {
            ["FrpmCanvasBrush"] = new SolidColorBrush(Color.Parse(canvas)),
            ["FrpmSurfaceBrush"] = new SolidColorBrush(Color.Parse(surface)),
            ["FrpmSubtleBrush"] = new SolidColorBrush(Color.Parse(subtle)),
            ["FrpmBorderBrush"] = new SolidColorBrush(Color.Parse(border)),
            ["FrpmInkBrush"] = new SolidColorBrush(Color.Parse(ink)),
            ["FrpmSecondaryInkBrush"] = new SolidColorBrush(Color.Parse(secondaryInk)),
            ["FrpmMutedBrush"] = new SolidColorBrush(Color.Parse(muted)),
            ["FrpmAccentBrush"] = new SolidColorBrush(accent),
            ["FrpmAccentSoftBrush"] = new SolidColorBrush(accentSoft),
            ["FrpmRunningBrush"] = new SolidColorBrush(Color.Parse("#16A34A")),
            ["FrpmRunningSoftBrush"] = new SolidColorBrush(Color.Parse("#1A16A34A")),
            ["FrpmWarningBrush"] = new SolidColorBrush(Color.Parse("#D97706")),
            ["FrpmWarningSoftBrush"] = new SolidColorBrush(Color.Parse("#1AD97706")),
            ["FrpmDangerBrush"] = new SolidColorBrush(Color.Parse("#DC2626")),
            ["FrpmDangerSoftBrush"] = new SolidColorBrush(Color.Parse("#1ADC2626")),
            // Legacy aliases for dialogs
            ["FrpmPrimaryBrush"] = new SolidColorBrush(accent),
            ["FrpmWindowBackgroundBrush"] = new SolidColorBrush(Color.Parse(canvas)),
            ["FrpmDividerBrush"] = new SolidColorBrush(Color.Parse(border)),
            ["FrpmCardBrush"] = new SolidColorBrush(Color.Parse(surface)),
            ["FrpmSubtleFillBrush"] = new SolidColorBrush(Color.Parse(subtle)),
            ["FrpmSecondaryTextBrush"] = new SolidColorBrush(Color.Parse(muted))
        };
    }

    private static Color TryParseColor(string? hex, Color fallback)
    {
        if (string.IsNullOrWhiteSpace(hex)) return fallback;
        try { return Color.Parse(hex); } catch { return fallback; }
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var workspace = Program.Runtime.Services.GetRequiredService<IFrpmWorkspace>();
            var oauth = Program.Runtime.Services.GetRequiredService<DesktopOAuthFlow>();
            _window = new MainWindow(workspace, oauth, Program.DataDirectory, ExitAsync);
            desktop.MainWindow = _window;
            _supportsTray = OperatingSystem.IsWindows() || Program.StartHidden;
            _window.TrayAvailable = _supportsTray;
            desktop.Startup += (_, _) =>
            {
                if (Program.StartHidden) desktop.MainWindow = null;
            };
            var menu = new NativeMenu();
            menu.Items.Add(MenuItem("打开 FRPM", () => { ShowWindow(); return Task.CompletedTask; }));
            menu.Items.Add(new NativeMenuItemSeparator());
            menu.Items.Add(MenuItem("启动全部隧道", () => _window.RunActionAsync(() => workspace.SetAllTunnelsRunningAsync(true))));
            menu.Items.Add(MenuItem("停止全部隧道", () => _window.RunActionAsync(() => workspace.SetAllTunnelsRunningAsync(false))));
            menu.Items.Add(MenuItem("打开日志文件夹", () => { DesktopShell.OpenDirectory(Path.Combine(Program.DataDirectory, "logs")); return Task.CompletedTask; }));
            menu.Items.Add(new NativeMenuItemSeparator());
            menu.Items.Add(MenuItem("退出 FRPM", ExitAsync));
            _tray = new TrayIcon { Icon = DesktopShell.Icon(), ToolTipText = "FRPM · 内网穿透控制台", Menu = menu };
            _tray.Clicked += (_, _) => ShowWindow();
            TrayIcon.SetIcons(this, new TrayIcons { _tray });
            desktop.ShutdownRequested += (_, args) => { args.Cancel = true; _ = ExitAsync(); };
            Program.Instance.Listen(() => Dispatcher.UIThread.Post(ShowWindow),
                () => Dispatcher.UIThread.Post(() => _ = ExitAsync()));
            _window.Opened += async (_, _) =>
            {
                if (_initialized) return;
                _initialized = true;
                if (!Program.StartHidden)
                {
                    _supportsTray = await DesktopShell.HasTraySupportAsync();
                    _window.TrayAvailable = _supportsTray;
                }
                await _window.InitializeAsync();
            };
        }
        base.OnFrameworkInitializationCompleted();
    }

    private NativeMenuItem MenuItem(string title, Func<Task> action)
    {
        var item = new NativeMenuItem(title);
        item.Click += async (_, _) =>
        {
            try { await action(); }
            catch (Exception ex) { if (!_exiting) _window?.ReportError(ex); }
        };
        return item;
    }

    private void ShowWindow()
    {
        if (_window is null || _exiting) return;
        _window.Show();
        if (_window.WindowState == WindowState.Minimized)
        {
            _window.WindowState = WindowState.Normal;
        }
        _window.Activate();
    }

    private async Task ExitAsync()
    {
        if (_exiting) return;
        _exiting = true;
        if (_window is not null) _window.AllowClose = true;
        _window?.StopRefreshing();
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            await Program.Runtime.StopAsync(timeout.Token);
        }
        finally
        {
            _tray?.Dispose();
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop) desktop.Shutdown();
        }
    }
}
