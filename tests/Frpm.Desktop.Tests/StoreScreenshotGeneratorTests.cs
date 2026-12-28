using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Frpm.Application;
using Frpm.Data;
using Frpm.Domain.Entities;
using Frpm.Domain.Enums;
using Frpm.Infrastructure.Providers;
using Frpm.Infrastructure.Runtime;
using Frpm.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Frpm.Desktop.Tests;

public sealed class StoreScreenshotGeneratorTests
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
        await Task.Delay(60, timeout.Token);
    }

    [AvaloniaFact]
    public async Task Generate_store_screenshots_when_requested()
    {
        var outputDir = Environment.GetEnvironmentVariable("FRPM_STORE_SCREENSHOT_DIR");
        if (string.IsNullOrWhiteSpace(outputDir)) return;

        await using var runtime = new TestRuntime();
        await runtime.StartAsync(seed: false);

        var factory = runtime.Host.Services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>();
        var protector = runtime.Host.Services.GetRequiredService<CredentialProtector>();

        await using (var db = await factory.CreateDbContextAsync())
        {
            var cfg = await db.SystemConfigurations.FirstOrDefaultAsync();
            if (cfg is not null)
            {
                cfg.ApplicationVersion = "2.0.4";
                cfg.LastStartedAt = DateTimeOffset.UtcNow.AddHours(-6).AddMinutes(-24);
            }

            var meAcc = new ProviderAccount
            {
                ProviderType = ProviderType.MeFrp,
                DisplayName = "ME Frp 主账号",
                ApiBaseUrl = "https://api.mefrp.com",
                Enabled = false,
                ProtectedCredentials = protector.Protect(new ProviderCredentials("demo-token", null, null, null)),
                LastSyncAt = DateTimeOffset.UtcNow.AddMinutes(-2),
                LastSyncSucceeded = true,
                LastSyncMessage = "同步完成",
                TrafficLimitBytes = 15L * 1024 * 1024 * 1024 * 1024,
                TrafficUsedBytes = 428L * 1024 * 1024 * 1024,
                BandwidthLimitBytes = 200L * 1024 * 1024 / 8,
                UserRole = "正式用户"
            };
            var sakuraAcc = new ProviderAccount
            {
                ProviderType = ProviderType.SakuraFrp,
                DisplayName = "SakuraFrp 办公",
                ApiBaseUrl = "https://api.natfrp.com/v4",
                Enabled = false,
                ProtectedCredentials = protector.Protect(new ProviderCredentials("demo-token", null, null, null)),
                LastSyncAt = DateTimeOffset.UtcNow.AddMinutes(-5),
                LastSyncSucceeded = true,
                LastSyncMessage = "同步完成",
                TrafficLimitBytes = 500L * 1024 * 1024 * 1024,
                TrafficUsedBytes = 86L * 1024 * 1024 * 1024,
                BandwidthLimitBytes = 100L * 1024 * 1024 / 8,
                UserRole = "普通用户"
            };
            var loliaAcc = new ProviderAccount
            {
                ProviderType = ProviderType.LoliaFrp,
                DisplayName = "LoliaFrp 备用",
                ApiBaseUrl = "https://api.lolia.link",
                Enabled = false,
                ProtectedCredentials = protector.Protect(new ProviderCredentials("demo-token", null, null, null)),
                LastSyncAt = DateTimeOffset.UtcNow.AddMinutes(-8),
                LastSyncSucceeded = true,
                LastSyncMessage = "同步完成",
                TrafficLimitBytes = 200L * 1024 * 1024 * 1024,
                TrafficUsedBytes = 12L * 1024 * 1024 * 1024,
                BandwidthLimitBytes = 64L * 1024 * 1024 / 8,
                UserRole = "标准会员"
            };

            var mePkg = new CliPackage
            {
                ProviderType = ProviderType.MeFrp,
                Version = "0.67.1",
                OperatingSystem = TunnelProcessSupervisor.CurrentOs(),
                Architecture = TunnelProcessSupervisor.CurrentArchitecture(),
                Sha256 = "e5294e1fc17ea10d01503a3ecef3717b6f7f3963e4fa490d0ba4c8aa27882673",
                InstallDirectory = runtime.Directory,
                ExecutablePath = Path.Combine(runtime.Directory, "mefrpc"),
                IsActive = true
            };
            var sakuraPkg = new CliPackage
            {
                ProviderType = ProviderType.SakuraFrp,
                Version = "0.51.0-sakura-11",
                OperatingSystem = TunnelProcessSupervisor.CurrentOs(),
                Architecture = TunnelProcessSupervisor.CurrentArchitecture(),
                Sha256 = "8b7d31a02c5f4e6a9d81234567890abcdef1234567890abcdef1234567890abc",
                InstallDirectory = runtime.Directory,
                ExecutablePath = Path.Combine(runtime.Directory, "sakurafrpc"),
                IsActive = true
            };
            db.AddRange(meAcc, sakuraAcc, loliaAcc, mePkg, sakuraPkg);

            var webLogPath = Path.Combine(runtime.Directory, "web-gateway.log");
            await File.WriteAllLinesAsync(webLogPath,
            [
                "2026-12-28 10:12:04.118 [I] 开始启动 ME Frp 客户端 v0.67.1，当前正在使用快捷启动",
                "2026-12-28 10:12:04.245 [I] 尝试连接到节点 中国香港 ① (hk-01.example.net:7000) ...",
                "2026-12-28 10:12:04.412 [I] [9b4f21c8a03e7d11] 登录节点成功，RunId: [9b4f21c8a03e7d11]",
                "2026-12-28 10:12:04.490 [I] [9b4f21c8a03e7d11] 隧道 [Web-Gateway] 登记成功",
                "2026-12-28 10:12:04.588 [I] [9b4f21c8a03e7d11] 启动 [https] 隧道 [Web-Gateway] 成功，已绑定 4 个自定义域名",
                "2026-12-28 10:18:22.019 [I] [9b4f21c8a03e7d11] 收到新的 HTTPS 连接 -> 127.0.0.1:443 (TLS 1.3)",
                "2026-12-28 10:21:05.844 [I] [9b4f21c8a03e7d11] 心跳检测正常，当前延迟 24 ms，隧道运行稳定"
            ]);

            var sshLogPath = Path.Combine(runtime.Directory, "dev-ssh.log");
            await File.WriteAllLinesAsync(sshLogPath,
            [
                "2026-12-28 09:40:10.102 [I] SakuraFrp frpc v0.51.0-sakura-11 启动成功",
                "2026-12-28 09:40:10.351 [I] [Dev-SSH] TCP 映射就绪 -> cn-sh-03.example.net:24822 -> 127.0.0.1:22"
            ]);

            var tWeb = new Tunnel
            {
                ProviderAccount = meAcc,
                RemoteId = "10001",
                Name = "Web-Gateway",
                Type = "https",
                NodeId = "11",
                NodeName = "中国香港 ①",
                LocalAddress = "127.0.0.1",
                LocalPort = 443,
                RemoteAddress = "app.example.com, api.example.com, docs.example.com, console.example.com",
                RuntimeState = TunnelRuntimeState.Running,
                DesiredState = TunnelDesiredState.Running,
                RemoteState = TunnelRemoteState.Active,
                TodayTrafficInBytes = 1_450_000_000,
                TodayTrafficOutBytes = 2_820_000_000,
                IsPinned = true
            };
            var tSsh = new Tunnel
            {
                ProviderAccount = sakuraAcc,
                RemoteId = "10002",
                Name = "Dev-SSH",
                Type = "tcp",
                NodeId = "28",
                NodeName = "上海电信 ②",
                LocalAddress = "127.0.0.1",
                LocalPort = 22,
                RemoteAddress = "cn-sh.example.net:24822",
                RuntimeState = TunnelRuntimeState.Running,
                DesiredState = TunnelDesiredState.Running,
                RemoteState = TunnelRemoteState.Active,
                TodayTrafficInBytes = 182_000_000,
                TodayTrafficOutBytes = 64_000_000,
                IsPinned = true
            };
            var tNas = new Tunnel
            {
                ProviderAccount = meAcc,
                RemoteId = "10003",
                Name = "Home-NAS",
                Type = "tcp",
                NodeId = "32",
                NodeName = "浙江/衢州 ①",
                LocalAddress = "192.168.1.10",
                LocalPort = 5000,
                RemoteAddress = "cn-zj.example.net:31500",
                RuntimeState = TunnelRuntimeState.Running,
                DesiredState = TunnelDesiredState.Running,
                RemoteState = TunnelRemoteState.Active,
                TodayTrafficInBytes = 612_000_000,
                TodayTrafficOutBytes = 1_940_000_000
            };
            var tRdp = new Tunnel
            {
                ProviderAccount = loliaAcc,
                RemoteId = "10004",
                Name = "Workstation-RDP",
                Type = "tcp",
                NodeId = "5",
                NodeName = "北京 BGP ①",
                LocalAddress = "127.0.0.1",
                LocalPort = 3389,
                RemoteAddress = "cn-bj.example.net:43389",
                RuntimeState = TunnelRuntimeState.Stopped,
                DesiredState = TunnelDesiredState.Stopped,
                RemoteState = TunnelRemoteState.Inactive
            };
            var tHidden = new Tunnel
            {
                ProviderAccount = meAcc,
                RemoteId = "10005",
                Name = "NAS-Docker-Media",
                Type = "http",
                NodeId = "11",
                NodeName = "中国香港 ①",
                LocalAddress = "127.0.0.1",
                LocalPort = 8096,
                RemoteAddress = "media.example.com",
                RuntimeState = TunnelRuntimeState.Stopped,
                DesiredState = TunnelDesiredState.Stopped,
                RemoteState = TunnelRemoteState.Active,
                IsHidden = true
            };

            db.AddRange(tWeb, tSsh, tNas, tRdp, tHidden);
            db.AddRange(
                new TunnelRun
                {
                    Tunnel = tWeb,
                    CliPackage = mePkg,
                    ProcessId = 28412,
                    ExecutablePath = mePkg.ExecutablePath,
                    LogPath = webLogPath,
                    StartedAt = DateTime.UtcNow.AddMinutes(-28),
                    EndedAt = null,
                    Summary = "隧道运行中"
                },
                new TunnelRun
                {
                    Tunnel = tSsh,
                    CliPackage = sakuraPkg,
                    ProcessId = 19204,
                    ExecutablePath = sakuraPkg.ExecutablePath,
                    LogPath = sshLogPath,
                    StartedAt = DateTime.UtcNow.AddHours(-1),
                    EndedAt = null,
                    Summary = "隧道运行中"
                },
                new TunnelRun
                {
                    Tunnel = tRdp,
                    CliPackage = mePkg,
                    ProcessId = 11048,
                    ExecutablePath = mePkg.ExecutablePath,
                    LogPath = sshLogPath,
                    StartedAt = DateTime.UtcNow.AddHours(-3),
                    EndedAt = DateTimeOffset.UtcNow.AddHours(-2),
                    ExitCode = 0,
                    Summary = "管理员手动停止。"
                });

            await db.SaveChangesAsync();
        }

        Directory.CreateDirectory(outputDir);
        var window = new MainWindow(
            runtime.Workspace,
            runtime.Host.Services.GetRequiredService<DesktopOAuthFlow>(),
            runtime.Directory,
            () => Task.CompletedTask)
        {
            TrayAvailable = true,
            Width = 1440,
            Height = 900
        };

        try
        {
            window.Show();
            await window.InitializeAsync();
            await Task.Delay(120);

            void SaveShot(string fileName)
            {
                using var frame = window.CaptureRenderedFrame();
                Assert.NotNull(frame);
                frame.Save(Path.Combine(outputDir, fileName), Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
            }

            await NavigateAndWaitAsync(window, "概览");
            SaveShot("01-overview-light.png");

            await NavigateAndWaitAsync(window, "隧道");
            SaveShot("02-tunnels.png");

            await NavigateAndWaitAsync(window, "供应商账号");
            SaveShot("03-providers.png");

            await NavigateAndWaitAsync(window, "运行日志");
            await Task.Delay(120);
            SaveShot("04-runs.png");

            await NavigateAndWaitAsync(window, "设置");
            if (window.DataContext is Frpm.Desktop.ViewModels.MainWindowViewModel mainVm)
            {
                mainVm.Settings.DataDirPath = @"C:\Users\Demo\AppData\Local\FRPM";
                await Task.Delay(30);
            }
            SaveShot("05-settings.png");

            // Switch to Dark Mode and capture Overview Dark
            var darkBtn = window.GetVisualDescendants().OfType<Button>().Single(b => b.Content?.ToString() == "深色模式");
            darkBtn.Command!.Execute(darkBtn.CommandParameter);
            await Task.Delay(80);
            await NavigateAndWaitAsync(window, "概览");
            SaveShot("06-overview-dark.png");
        }
        finally
        {
            window.AllowClose = true;
            window.StopRefreshing();
            window.Close();
        }
    }
}
