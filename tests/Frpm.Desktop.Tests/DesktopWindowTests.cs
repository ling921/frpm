using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Styling;
using Avalonia.VisualTree;
using FluentAvalonia.Styling;
using Frpm.Application;
using Frpm.Data;
using Frpm.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

[assembly: AvaloniaTestApplication(typeof(Frpm.Desktop.Tests.TestAppBuilder))]

namespace Frpm.Desktop.Tests;

public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<TestApplication>()
        .WithInterFont().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}

public sealed class TestApplication : Avalonia.Application
{
    public override void Initialize()
    {
        DesktopApplication.ApplyThemeResources(this, "#4F46E5", "#6366F1");
        Styles.Add(new FluentAvaloniaTheme
        {
            PreferSystemTheme = false,
            PreferUserAccentColor = false
        });
        Styles.Add(new StyleInclude(new Uri("avares://Frpm.Desktop/"))
        {
            Source = new Uri("avares://Avalonia.Controls.ColorPicker/Themes/Fluent/Fluent.xaml")
        });
        Styles.Add(new StyleInclude(new Uri("avares://Frpm.Desktop/"))
        {
            Source = new Uri("avares://Frpm.Desktop/Themes/ModernTheme.axaml")
        });
    }
}

public sealed class DesktopWindowTests
{
    private static async Task NavigateAndWaitAsync(MainWindow window, string pageLabel)
    {
        var sidebar = window.FindControl<StackPanel>("SidebarNav")!;
        var navBtn = sidebar.GetVisualDescendants().OfType<Button>()
            .Single(b => b.Content?.ToString() == pageLabel
                || b.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == pageLabel));
        navBtn.Command!.Execute(navBtn.CommandParameter);

        var busy = window.FindControl<ProgressBar>("BusyBar")!;
        var title = window.FindControl<TextBlock>("PageTitle")!;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (busy.IsVisible || title.Text != pageLabel)
            await Task.Delay(15, timeout.Token);
        await Task.Delay(30, timeout.Token);
    }

    [AvaloniaFact]
    public async Task Closing_to_tray_keeps_runtime_alive_and_reopening_restores_window()
    {
        await using var runtime = new TestRuntime();
        await runtime.StartAsync();
        var exits = 0;
        var window = new MainWindow(runtime.Workspace, runtime.Host.Services.GetRequiredService<DesktopOAuthFlow>(), runtime.Directory,
            () => { exits++; return Task.CompletedTask; })
        { TrayAvailable = true };
        try
        {
            window.Show();
            await window.InitializeAsync();
            window.Close();
            Assert.False(window.IsVisible);
            Assert.Equal(0, exits);
            Assert.Equal(0, runtime.Supervisor.Shutdowns);
            Assert.Equal(0, (await runtime.Workspace.GetDashboardAsync()).TunnelCount);
            window.Show();
            Assert.True(window.IsVisible);
        }
        finally { window.AllowClose = true; window.StopRefreshing(); window.Close(); }
        await runtime.Host.StopAsync();
        Assert.True(runtime.Supervisor.PreservedDesiredState);
    }

    [AvaloniaFact]
    public async Task All_native_pages_load_against_shared_services_without_web_host()
    {
        await using var runtime = new TestRuntime();
        await runtime.StartAsync(seed: true);
        var window = new MainWindow(runtime.Workspace, runtime.Host.Services.GetRequiredService<DesktopOAuthFlow>(), runtime.Directory, () => Task.CompletedTask)
        { TrayAvailable = true };
        try
        {
            window.Show();
            await window.InitializeAsync();
            var busy = window.FindControl<ProgressBar>("BusyBar")!;
            var pages = new[] { "概览", "隧道", "供应商账号", "CLI 版本", "运行日志", "设置" };
            for (var index = 0; index < pages.Length; index++)
            {
                await NavigateAndWaitAsync(window, pages[index]);
                var status = window.FindControl<TextBlock>("StatusMessage")!.Text ?? "";
                Assert.DoesNotContain("操作失败", status);

                var buttonLabels = window.GetVisualDescendants().OfType<Button>()
                    .Where(b => b.IsEffectivelyVisible)
                    .Select(button => button.Content?.ToString()).Where(label => label is not null).ToArray();
                if (pages[index] == "隧道")
                {
                    Assert.Equal(2, buttonLabels.Count(label => label == "启动"));
                    Assert.DoesNotContain("停止", buttonLabels);
                }
                if (pages[index] == "CLI 版本")
                {
                    Assert.DoesNotContain("设为活动版本", buttonLabels);
                    Assert.DoesNotContain("删除版本", buttonLabels);
                }

                if (Environment.GetEnvironmentVariable("FRPM_UI_ARTIFACT_DIRECTORY") is { Length: > 0 } output)
                {
                    System.IO.Directory.CreateDirectory(output);
                    using var frame = window.CaptureRenderedFrame();
                    Assert.NotNull(frame);
                    frame.Save(Path.Combine(output, $"desktop-page-{index}.png"));
                }
            }

            // Switch to dark theme in Settings and save
            var darkBtn = window.GetVisualDescendants().OfType<Button>().Single(b => b.Content?.ToString() == "深色模式");
            darkBtn.Command!.Execute(darkBtn.CommandParameter);
            var save = window.GetVisualDescendants().OfType<Button>().Single(b => b.Content?.ToString() == "保存外观");
            save.Command!.Execute(save.CommandParameter);
            using var saveTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            while (busy.IsVisible) await Task.Delay(15, saveTimeout.Token);
            await Task.Delay(30, saveTimeout.Token);
            Assert.Equal(ThemeVariant.Dark, window.ActualThemeVariant);
            Assert.Equal("dark", (await runtime.Workspace.GetPreferencesAsync()).ThemeMode);

            await NavigateAndWaitAsync(window, "概览");
            if (Environment.GetEnvironmentVariable("FRPM_UI_ARTIFACT_DIRECTORY") is { Length: > 0 } darkOutput)
            {
                using var darkFrame = window.CaptureRenderedFrame();
                darkFrame!.Save(Path.Combine(darkOutput, "desktop-dark.png"));
            }
        }
        finally { window.AllowClose = true; window.StopRefreshing(); window.Close(); }
    }

    [Fact]
    public async Task Local_preferences_and_database_migrations_work_without_blazor_authentication()
    {
        await using var runtime = new TestRuntime();
        await runtime.StartAsync();
        var prefs = await runtime.Workspace.SavePreferencesAsync(new("dark", "#4f46e5", "#52606d", "#6366f1", "#a1a1aa"));
        Assert.Equal("dark", prefs.ThemeMode);
        Assert.Equal(prefs, await runtime.Workspace.GetPreferencesAsync());
        Assert.Equal(1, runtime.Supervisor.Restores);
        Assert.True(File.Exists(Path.Combine(runtime.Directory, "frpm.db")));
        Assert.DoesNotContain(runtime.Host.GetType().Assembly.GetReferencedAssemblies(), a => a.Name?.Contains("Blazor") == true);
    }

    [Fact]
    public async Task Linux_startup_setting_adds_a_background_entry_and_can_remove_it()
    {
        var root = Path.Combine(Path.GetTempPath(), $"frpm-startup-{Guid.NewGuid():N}");
        var executable = Path.Combine(root, "FRPM Client", "Frpm Desktop");
        var autostartDirectory = Path.Combine(root, "config", "autostart");
        var startup = new DesktopStartupManager(executable, autostartDirectory, DesktopStartupPlatform.Linux);
        try
        {
            Assert.False(await startup.IsEnabledAsync());
            await startup.SetEnabledAsync(true);
            Assert.True(await startup.IsEnabledAsync());
            var entry = await File.ReadAllTextAsync(Path.Combine(autostartDirectory, "frpm.desktop"));
            Assert.StartsWith("[Desktop Entry]", entry);
            Assert.Contains("FRPM Client", entry);
            Assert.Contains(" --background", entry);

            await startup.SetEnabledAsync(false);
            Assert.False(await startup.IsEnabledAsync());
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task Bulk_tunnel_actions_skip_tunnels_already_in_requested_state()
    {
        await using var runtime = new TestRuntime();
        await runtime.StartAsync(seed: true);
        var factory = runtime.Host.Services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>();
        await using (var db = await factory.CreateDbContextAsync())
        {
            var tunnel = await db.Tunnels.OrderBy(item => item.Name).FirstAsync();
            tunnel.RuntimeState = TunnelRuntimeState.Running;
            await db.SaveChangesAsync();
        }
        await runtime.Workspace.SetAllTunnelsRunningAsync(true);
        Assert.Equal(1, runtime.Supervisor.Starts);
        await runtime.Workspace.SetAllTunnelsRunningAsync(false);
        Assert.Equal(1, runtime.Supervisor.Stops);
    }

    [AvaloniaFact]
    public async Task Tunnel_rows_show_start_or_stop_based_on_runtime_state()
    {
        await using var runtime = new TestRuntime();
        await runtime.StartAsync(seed: true);
        var factory = runtime.Host.Services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>();
        await using (var db = await factory.CreateDbContextAsync())
        {
            var tunnel = await db.Tunnels.OrderBy(item => item.Name).FirstAsync();
            tunnel.RuntimeState = TunnelRuntimeState.Running;
            await db.SaveChangesAsync();
        }
        var window = new MainWindow(runtime.Workspace,
            runtime.Host.Services.GetRequiredService<DesktopOAuthFlow>(), runtime.Directory, () => Task.CompletedTask)
        { TrayAvailable = true };
        try
        {
            window.Show();
            await window.InitializeAsync();
            await NavigateAndWaitAsync(window, "隧道");
            var labels = window.GetVisualDescendants().OfType<Button>()
                .Where(b => b.IsEffectivelyVisible)
                .Select(button => button.Content?.ToString()).ToArray();
            Assert.Equal(1, labels.Count(label => label == "启动"));
            Assert.Equal(1, labels.Count(label => label == "停止"));
        }
        finally { window.AllowClose = true; window.StopRefreshing(); window.Close(); }
    }

    [AvaloniaFact]
    public async Task Tunnel_page_supports_batch_selection_and_batch_toolbar()
    {
        await using var runtime = new TestRuntime();
        await runtime.StartAsync(seed: true);
        var window = new MainWindow(runtime.Workspace,
            runtime.Host.Services.GetRequiredService<DesktopOAuthFlow>(), runtime.Directory, () => Task.CompletedTask)
        { TrayAvailable = true };
        try
        {
            window.Show();
            await window.InitializeAsync();
            await NavigateAndWaitAsync(window, "隧道");

            var checkBoxes = window.GetVisualDescendants().OfType<CheckBox>().Where(c => c.IsEffectivelyVisible).ToArray();
            Assert.Equal(2, checkBoxes.Length);

            var initialButtons = window.GetVisualDescendants().OfType<Button>()
                .Where(b => b.IsEffectivelyVisible)
                .Select(b => b.Content?.ToString()).ToArray();
            Assert.DoesNotContain("批量启动", initialButtons);

            checkBoxes[0].IsChecked = true;

            var buttonsWithSelection = window.GetVisualDescendants().OfType<Button>()
                .Where(b => b.IsEffectivelyVisible)
                .Select(b => b.Content?.ToString()).ToArray();
            Assert.Contains("批量启动", buttonsWithSelection);
            Assert.Contains("批量停止", buttonsWithSelection);
            Assert.Contains("批量删除", buttonsWithSelection);

            var cancelBtn = window.GetVisualDescendants().OfType<Button>().Single(b => b.Content?.ToString() == "取消选择");
            cancelBtn.Command!.Execute(cancelBtn.CommandParameter);

            var buttonsAfterCancel = window.GetVisualDescendants().OfType<Button>()
                .Where(b => b.IsEffectivelyVisible)
                .Select(b => b.Content?.ToString()).ToArray();
            Assert.DoesNotContain("批量启动", buttonsAfterCancel);
        }
        finally { window.AllowClose = true; window.StopRefreshing(); window.Close(); }
    }

    [Fact]
    public async Task Workspace_batch_operations_execute_and_report_results()
    {
        await using var runtime = new TestRuntime();
        await runtime.StartAsync(seed: true);
        var tunnels = await runtime.Workspace.GetTunnelsAsync();
        var tunnelIds = tunnels.Select(t => t.Id).ToArray();
        Assert.Equal(2, tunnelIds.Length);

        var startResult = await runtime.Workspace.StartTunnelsAsync(tunnelIds);
        Assert.Equal(2, startResult.SuccessCount);
        Assert.False(startResult.HasErrors);
        Assert.Equal(2, runtime.Supervisor.Starts);

        var stopResult = await runtime.Workspace.StopTunnelsAsync(tunnelIds);
        Assert.Equal(2, stopResult.SuccessCount);
        Assert.False(stopResult.HasErrors);
        Assert.Equal(2, runtime.Supervisor.Stops);

        var deleteResult = await runtime.Workspace.DeleteTunnelsAsync(tunnelIds);
        Assert.Equal(2, deleteResult.SuccessCount);
        Assert.False(deleteResult.HasErrors);

        var remainingTunnels = await runtime.Workspace.GetTunnelsAsync();
        Assert.Empty(remainingTunnels);
    }

    [AvaloniaFact]
    public void NodeSelectorDialog_constructs_and_filters_without_null_reference()
    {
        var nodes = new[]
        {
            new Frpm.Abstractions.Models.ProviderNodeModel(
                Id: "28",
                Name: "绍兴电信-1",
                Region: "浙江",
                Address: "cn-zj.example.com",
                Description: "测试节点",
                Available: true,
                LoadPercent: 32,
                IsOnline: true,
                Bandwidth: "100Mbps",
                TrafficRatio: 1.0,
                IsVip: false,
                NeedKyc: true,
                NeedBeian: false,
                AllowedTypes: "tcp,udp"),
            new Frpm.Abstractions.Models.ProviderNodeModel(
                Id: "42",
                Name: "香港 VIP-1",
                Region: "香港",
                Address: "hk.example.com",
                Description: "建站节点",
                Available: true,
                LoadPercent: 18,
                IsOnline: true,
                Bandwidth: "200Mbps",
                TrafficRatio: 1.5,
                IsVip: true,
                NeedKyc: false,
                NeedBeian: false,
                AllowedTypes: "tcp,http,https")
        };

        var dialog = new NodeSelectorDialog(nodes, selectedNodeId: "28", defaultProtocol: "tcp");
        try
        {
            dialog.Show();
            Assert.Equal("28", dialog.SelectedNode?.Id);
        }
        finally
        {
            dialog.Close();
        }
    }

    [Fact]
    public void Window_state_store_restores_valid_position_and_recovers_offscreen_coordinates()
    {
        var primary = new PixelRect(0, 0, 1920, 1040);
        var secondary = new PixelRect(1920, 0, 1920, 1040);

        // 1. Valid saved position on secondary monitor is preserved
        var valid = DesktopWindowStateStore.ResolvePlacement(
            new SavedWindowState(2100, 120, 1360, 860, IsMaximized: false),
            [primary, secondary],
            minWidth: 980,
            minHeight: 640,
            scaling: 1.0);
        Assert.NotNull(valid);
        Assert.False(valid!.UseCenterScreen);
        Assert.Equal(new PixelPoint(2100, 120), valid.Position);
        Assert.Equal(1360, valid.Width);
        Assert.Equal(860, valid.Height);

        // 2. Unplugged secondary monitor (or Windows -32000 minimized coords) falls back to CenterScreen
        var unplugged = DesktopWindowStateStore.ResolvePlacement(
            new SavedWindowState(2100, 120, 1360, 860, IsMaximized: true),
            [primary],
            minWidth: 980,
            minHeight: 640,
            scaling: 1.0);
        Assert.NotNull(unplugged);
        Assert.True(unplugged!.UseCenterScreen);
        Assert.Null(unplugged.Position);
        Assert.True(unplugged.IsMaximized);

        // 3. Oversized dimensions clamp cleanly to primary working area
        var oversized = DesktopWindowStateStore.ResolvePlacement(
            new SavedWindowState(-32000, -32000, 3200, 2000, IsMaximized: false),
            [primary],
            minWidth: 980,
            minHeight: 640,
            scaling: 1.0);
        Assert.NotNull(oversized);
        Assert.True(oversized!.UseCenterScreen);
        Assert.Equal(1920, oversized.Width);
        Assert.Equal(1040, oversized.Height);

        // 4. Round-trip save & load on disk
        var dir = Path.Combine(Path.GetTempPath(), $"frpm-winstate-{Guid.NewGuid():N}");
        try
        {
            var saved = new SavedWindowState(240, 140, 1280, 840, IsMaximized: false);
            DesktopWindowStateStore.Save(dir, saved);
            Assert.Equal(saved, DesktopWindowStateStore.Load(dir));
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public async Task Hiding_and_pinning_tunnels_updates_visibility_sorting_and_stops_autostart()
    {
        await using var runtime = new TestRuntime();
        await runtime.StartAsync(seed: true);
        var factory = runtime.Host.Services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>();

        var tunnels = await runtime.Workspace.GetTunnelsAsync();
        Assert.Equal(2, tunnels.Count);
        var first = tunnels[0];
        var second = tunnels[1];

        // Pin second tunnel -> moves to top
        await runtime.Workspace.SetTunnelPinnedAsync(second.Id, true);
        var afterPin = await runtime.Workspace.GetTunnelsAsync();
        Assert.Equal(second.Id, afterPin[0].Id);
        Assert.True(afterPin[0].IsPinned);

        // Simulate first tunnel failed with DesiredState=Running
        await using (var db = await factory.CreateDbContextAsync())
        {
            var entity = await db.Tunnels.SingleAsync(t => t.Id == first.Id);
            entity.DesiredState = TunnelDesiredState.Running;
            entity.RuntimeState = TunnelRuntimeState.Failed;
            await db.SaveChangesAsync();
        }

        var failedSnapshot = (await runtime.Workspace.GetTunnelsAsync()).Single(t => t.Id == first.Id);
        Assert.True(Frpm.Abstractions.Models.TunnelActionEvaluator.CanStop(failedSnapshot, out _));

        // Hiding a tunnel with DesiredState=Running stops it and excludes it from Dashboard & StartAll
        await runtime.Workspace.SetTunnelHiddenAsync(first.Id, true);
        Assert.Equal(1, runtime.Supervisor.Stops);

        var dashboard = await runtime.Workspace.GetDashboardAsync();
        Assert.Equal(1, dashboard.TunnelCount);

        await runtime.Workspace.SetAllTunnelsRunningAsync(true);
        Assert.Equal(1, runtime.Supervisor.Starts);
    }

    [AvaloniaFact]
    public async Task Failed_tunnel_with_desired_running_shows_stop_autostart_button()
    {
        await using var runtime = new TestRuntime();
        await runtime.StartAsync(seed: true);
        var factory = runtime.Host.Services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>();
        await using (var db = await factory.CreateDbContextAsync())
        {
            var tunnel = await db.Tunnels.OrderBy(item => item.Name).FirstAsync();
            tunnel.DesiredState = TunnelDesiredState.Running;
            tunnel.RuntimeState = TunnelRuntimeState.Failed;
            tunnel.RuntimeMessage = "远端隧道当前已在其他设备在线运行";
            await db.SaveChangesAsync();
        }

        var window = new MainWindow(runtime.Workspace,
            runtime.Host.Services.GetRequiredService<DesktopOAuthFlow>(), runtime.Directory, () => Task.CompletedTask)
        { TrayAvailable = true };
        try
        {
            window.Show();
            await window.InitializeAsync();
            await NavigateAndWaitAsync(window, "隧道");
            var stopAutoBtn = window.GetVisualDescendants().OfType<Button>()
                .Single(b => b.IsEffectivelyVisible && b.Content?.ToString() == "停止自启");
            stopAutoBtn.Command!.Execute(stopAutoBtn.CommandParameter);
            await Task.Delay(50);
            Assert.Equal(1, runtime.Supervisor.Stops);
        }
        finally { window.AllowClose = true; window.StopRefreshing(); window.Close(); }
    }
}
